using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using PrecisionRange.App;
using PrecisionRange.Domain.Session;
using PrecisionRange.Networking;
using PrecisionRange.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PrecisionRange.Tests.PlayMode
{
    /// <summary>
    /// Smoke tests for the real scene: wiring, the session lifecycle, and UDP commands reaching the session through
    /// the main thread. Sessions are never completed here, so nothing is added to the local history or the database.
    /// The UDP tests need the ports in network.json to be free (close any running copy of the game first).
    /// </summary>
    public class RangeSceneTests
    {
        private const string SceneName = "Range";
        private const float TimeoutSeconds = 3f;

        private RangeBootstrap _bootstrap;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return null;
            _bootstrap = UnityEngine.Object.FindAnyObjectByType<RangeBootstrap>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // Replacing the scene destroys the bootstrap, which stops the listener and releases its ports.
            Scene empty = SceneManager.CreateScene("Empty " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(SceneName);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_StartsWithEverythingConnected()
        {
            Assert.That(_bootstrap, Is.Not.Null, "The scene has a RangeBootstrap.");
            Assert.That(_bootstrap.enabled, Is.True, "RangeBootstrap disables itself when a reference is missing.");
            Assert.That(_bootstrap.Controller, Is.Not.Null);
            Assert.That(_bootstrap.Controller.Recorder.State, Is.EqualTo(SessionState.Idle));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SessionControls_FollowTheSessionFlow()
        {
            RangeSessionController controller = _bootstrap.Controller;

            controller.StartSession();
            Assert.That(controller.Recorder.State, Is.EqualTo(SessionState.Running));
            double before = controller.Recorder.RemainingSeconds;
            yield return new WaitForSeconds(0.3f);
            Assert.That(controller.Recorder.RemainingSeconds, Is.LessThan(before), "The clock runs while the session is running.");

            controller.PauseSession();
            Assert.That(controller.Recorder.State, Is.EqualTo(SessionState.Paused));
            double paused = controller.Recorder.RemainingSeconds;
            yield return new WaitForSeconds(0.3f);
            Assert.That(controller.Recorder.RemainingSeconds, Is.EqualTo(paused), "The clock stops while paused.");

            controller.ResumeSession();
            Assert.That(controller.Recorder.State, Is.EqualTo(SessionState.Running));
        }

        [UnityTest]
        public IEnumerator BeforeStart_TheBriefingCardIsShown()
        {
            SessionOverlayView overlay = Overlay();
            yield return null;

            Assert.That(overlay.Shown, Is.EqualTo(SessionCard.Briefing));
        }

        [UnityTest]
        public IEnumerator Pausing_ShowsThePauseCardAndLowersTheScope()
        {
            SessionOverlayView overlay = Overlay();
            RangeSessionController controller = _bootstrap.Controller;

            controller.StartSession();
            yield return null;
            Assert.That(overlay.Shown, Is.EqualTo(SessionCard.None), "No card covers the range while shooting.");

            controller.PauseSession();
            yield return new WaitForSeconds(0.5f);
            Assert.That(overlay.Shown, Is.EqualTo(SessionCard.Pause));
            Assert.That(UnityEngine.Object.FindAnyObjectByType<PrecisionRange.Shooting.CameraRig>().IsScoped, Is.False);

            controller.ResumeSession();
            yield return null;
            Assert.That(overlay.Shown, Is.EqualTo(SessionCard.None));
        }

        [UnityTest]
        public IEnumerator Udp_PingIsAnsweredAndStartReachesTheSession()
        {
            int port = ListeningPort();
            using (var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                Task<UdpReceiveResult> reply = Send(client, "PR1;PING", port);
                yield return WaitFor(() => reply.IsCompleted);
                Assert.That(Encoding.UTF8.GetString(reply.Result.Buffer), Does.StartWith("PR1;OK;PING;state=Idle"));

                reply = Send(client, "PR1;START", port);
                yield return WaitFor(() => reply.IsCompleted);
                Assert.That(Encoding.UTF8.GetString(reply.Result.Buffer), Is.EqualTo("PR1;OK;START"));
                Assert.That(_bootstrap.Controller.Recorder.State, Is.EqualTo(SessionState.Running));

                reply = Send(client, "PR1;FIRE", port);
                yield return WaitFor(() => reply.IsCompleted);
                Assert.That(Encoding.UTF8.GetString(reply.Result.Buffer), Does.StartWith("PR1;ERROR;unknown command"));
                Assert.That(_bootstrap.Remote.MalformedCount, Is.EqualTo(1));
            }
        }

        [UnityTest]
        public IEnumerator RemoteResume_ClosesTheRestartQuestion()
        {
            RangeSessionController controller = _bootstrap.Controller;
            ConfirmDialogView dialog = UnityEngine.Object.FindAnyObjectByType<ConfirmDialogView>(FindObjectsInactive.Include);
            controller.StartSession();
            yield return new WaitForSeconds(0.2f);

            controller.RequestRestart();
            Assert.That(dialog.IsOpen, Is.True);
            Assert.That(controller.Recorder.State, Is.EqualTo(SessionState.Paused));

            int port = ListeningPort();
            using (var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                Task<UdpReceiveResult> reply = Send(client, "PR1;RESUME", port);
                yield return WaitFor(() => reply.IsCompleted);
            }

            Assert.That(controller.Recorder.State, Is.EqualTo(SessionState.Running));
            Assert.That(dialog.IsOpen, Is.False, "The question no longer applies once the session has resumed.");
        }

        [UnityTest]
        public IEnumerator LeavingTheScene_ReleasesTheUdpPorts()
        {
            int port = ListeningPort();

            Scene empty = SceneManager.CreateScene("Released " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(SceneName);
            yield return null;

            using (var probe = new UdpClient(AddressFamily.InterNetwork))
            {
                probe.Client.ExclusiveAddressUse = true;
                Assert.DoesNotThrow(() => probe.Client.Bind(new IPEndPoint(IPAddress.Loopback, port)));
            }

            // Reload so TearDown has a Range scene to unload.
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
        }

        private static SessionOverlayView Overlay()
        {
            SessionOverlayView overlay = UnityEngine.Object.FindAnyObjectByType<SessionOverlayView>(FindObjectsInactive.Include);
            Assume.That(overlay, Is.Not.Null, "The interface has no session cards; run Precision Range > Update UI Prefabs.");
            return overlay;
        }

        private int ListeningPort()
        {
            Assume.That(_bootstrap.Remote.UnavailableReason, Is.Null, "The UDP listener is switched off in network.json.");
            UdpPortStatus port = _bootstrap.Remote.Ports.FirstOrDefault(status => status.Listening);
            Assume.That(port, Is.Not.Null, "No UDP port could be opened; close any running copy of the game.");
            return port.Port;
        }

        private static Task<UdpReceiveResult> Send(UdpClient client, string text, int port)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            client.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, port));
            return client.ReceiveAsync();
        }

        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float waited = 0f;
            while (!condition() && waited < TimeoutSeconds)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.That(condition(), Is.True, "Timed out waiting for a reply.");
        }
    }
}
