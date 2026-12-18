using System.Text;
using NUnit.Framework;
using PrecisionRange.Networking;

namespace PrecisionRange.Tests.EditMode.Runtime
{
    public class RemoteMessageParserTests
    {
        [TestCase("PR1;START", RemoteCommandType.Start)]
        [TestCase("PR1;PAUSE", RemoteCommandType.Pause)]
        [TestCase("PR1;RESUME", RemoteCommandType.Resume)]
        [TestCase("PR1;END", RemoteCommandType.End)]
        [TestCase("PR1;PING", RemoteCommandType.Ping)]
        [TestCase("pr1;start", RemoteCommandType.Start)]
        [TestCase("  PR1 ; Pause \r\n", RemoteCommandType.Pause)]
        public void Commands_Parse(string message, RemoteCommandType expected)
        {
            ParseResult result = RemoteMessageParser.Parse(message);

            Assert.That(result.Success, Is.True, result.Error);
            Assert.That(result.Command.Type, Is.EqualTo(expected));
        }

        [Test]
        public void Note_KeepsTextIncludingSemicolons()
        {
            ParseResult result = RemoteMessageParser.Parse("PR1;NOTE;wind 2 m/s; gusting");

            Assert.That(result.Command.Type, Is.EqualTo(RemoteCommandType.Note));
            Assert.That(result.Command.Text, Is.EqualTo("wind 2 m/s; gusting"));
        }

        [Test]
        public void Note_CannotInjectRichText()
        {
            ParseResult result = RemoteMessageParser.Parse("PR1;NOTE;<color=red>hi</color>\u0007");

            Assert.That(result.Command.Text, Is.EqualTo("(color=red)hi(/color)"));
        }

        [TestCase("", "empty message")]
        [TestCase("   ", "empty message")]
        [TestCase("START", "missing 'PR1;' prefix")]
        [TestCase("PR2;START", "missing 'PR1;' prefix")]
        [TestCase("PR1", "missing command")]
        [TestCase("PR1;", "missing command")]
        [TestCase("PR1;FIRE", "unknown command 'FIRE'")]
        [TestCase("PR1;START;now", "START takes no text")]
        [TestCase("PR1;NOTE", "NOTE needs text, for example PR1;NOTE;wind picking up")]
        [TestCase("PR1;NOTE;   ", "NOTE needs text, for example PR1;NOTE;wind picking up")]
        public void Malformed_IsRejectedWithReason(string message, string error)
        {
            ParseResult result = RemoteMessageParser.Parse(message);

            Assert.That(result.Success, Is.False);
            Assert.That(result.Error, Is.EqualTo(error));
        }

        [Test]
        public void LongNote_IsRejected()
        {
            ParseResult result = RemoteMessageParser.Parse("PR1;NOTE;" + new string('x', RemoteMessageParser.MaxNoteLength + 1));

            Assert.That(result.Success, Is.False);
        }

        [Test]
        public void OversizedPacket_IsRejected()
        {
            var data = new byte[RemoteMessageParser.MaxMessageBytes + 1];

            Assert.That(RemoteMessageParser.Parse(data, data.Length).Success, Is.False);
        }

        [Test]
        public void InvalidUtf8_IsRejected()
        {
            byte[] data = { 0x50, 0x52, 0x31, 0x3B, 0xC3, 0x28 };

            ParseResult result = RemoteMessageParser.Parse(data, data.Length);

            Assert.That(result.Success, Is.False);
            Assert.That(result.Error, Is.EqualTo("not valid UTF-8 text"));
        }

        [Test]
        public void Bytes_ParseLikeText()
        {
            byte[] data = Encoding.UTF8.GetBytes("PR1;END");

            Assert.That(RemoteMessageParser.Parse(data, data.Length).Command.Type, Is.EqualTo(RemoteCommandType.End));
        }
    }
}
