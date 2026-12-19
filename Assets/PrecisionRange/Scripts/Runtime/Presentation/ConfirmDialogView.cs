using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>
    /// Modal confirmation dialog. Place this component on an always-active object and point <c>_root</c> at the
    /// full-screen overlay, which blocks clicks to the scene while the dialog is open.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ConfirmDialogView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _messageText;
        [SerializeField] private Button _confirmButton;
        [SerializeField] private TMP_Text _confirmLabel;
        [SerializeField] private Button _cancelButton;

        private Action _onConfirm;
        private Action _onCancel;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Show(string title, string message, string confirmLabel, Action onConfirm, Action onCancel)
        {
            _titleText.text = title;
            _messageText.text = message;
            _confirmLabel.text = confirmLabel;
            _onConfirm = onConfirm;
            _onCancel = onCancel;
            _root.SetActive(true);
        }

        /// <summary>Closes the dialog without running either action, for when the question no longer applies.</summary>
        public void Dismiss()
        {
            if (IsOpen)
            {
                Close(null);
            }
        }

        private void Awake()
        {
            _root.SetActive(false);
        }

        private void OnEnable()
        {
            _confirmButton.onClick.AddListener(HandleConfirm);
            _cancelButton.onClick.AddListener(HandleCancel);
        }

        private void OnDisable()
        {
            _confirmButton.onClick.RemoveListener(HandleConfirm);
            _cancelButton.onClick.RemoveListener(HandleCancel);
        }

        private void HandleConfirm() => Close(_onConfirm);

        private void HandleCancel() => Close(_onCancel);

        // Callbacks are cleared before being invoked, so a callback that opens a new dialog is not affected.
        private void Close(Action callback)
        {
            _root.SetActive(false);
            _onConfirm = null;
            _onCancel = null;
            callback?.Invoke();
        }
    }
}
