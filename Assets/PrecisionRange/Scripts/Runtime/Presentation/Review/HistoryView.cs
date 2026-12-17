using System;
using System.Collections.Generic;
using System.Globalization;
using PrecisionRange.Domain.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PrecisionRange.Presentation
{
    /// <summary>List of completed sessions kept on this machine, newest first. Selecting one opens its results.</summary>
    [DisallowMultipleComponent]
    public sealed class HistoryView : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private HistoryRowView _rowTemplate;
        [SerializeField] private RectTransform _rowContainer;
        [SerializeField] private TMP_Text _summaryText;
        [SerializeField] private TMP_Text _emptyText;
        [SerializeField] private Button _openFolderButton;
        [SerializeField] private Button _closeButton;

        private readonly List<HistoryRowView> _rows = new List<HistoryRowView>();

        public event Action<SessionSnapshot> SessionSelected;

        public event Action OpenFolderRequested;

        public event Action CloseRequested;

        public bool IsOpen => _root.activeSelf;

        /// <param name="unreadableCount">Files in the folder that could not be loaded.</param>
        public void Show(IReadOnlyList<SessionSnapshot> sessions, int unreadableCount, string folderPath)
        {
            _rowTemplate.gameObject.SetActive(false);
            while (_rows.Count < sessions.Count)
            {
                HistoryRowView row = Instantiate(_rowTemplate, _rowContainer);
                row.name = $"Session Row {_rows.Count + 1}";
                row.Selected += OnRowSelected;
                _rows.Add(row);
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < sessions.Count;
                _rows[i].gameObject.SetActive(used);
                if (used)
                {
                    _rows[i].Show(sessions[i], i % 2 == 1);
                }
            }

            _emptyText.gameObject.SetActive(sessions.Count == 0);
            string summary = string.Format(
                CultureInfo.InvariantCulture,
                "{0} saved {1} in {2}",
                sessions.Count,
                sessions.Count == 1 ? "session" : "sessions",
                folderPath);
            if (unreadableCount > 0)
            {
                summary += string.Format(CultureInfo.InvariantCulture, "\n{0} unreadable {1} skipped (see the log for details).", unreadableCount, unreadableCount == 1 ? "file was" : "files were");
            }

            _summaryText.text = summary;
            _root.SetActive(true);
        }

        public void Hide() => _root.SetActive(false);

        private void Awake() => _root.SetActive(false);

        private void OnEnable()
        {
            _openFolderButton.onClick.AddListener(OnOpenFolderClicked);
            _closeButton.onClick.AddListener(OnCloseClicked);
        }

        private void OnDisable()
        {
            _openFolderButton.onClick.RemoveListener(OnOpenFolderClicked);
            _closeButton.onClick.RemoveListener(OnCloseClicked);
        }

        private void OnDestroy()
        {
            foreach (HistoryRowView row in _rows)
            {
                if (row != null)
                {
                    row.Selected -= OnRowSelected;
                }
            }
        }

        private void OnRowSelected(SessionSnapshot snapshot) => SessionSelected?.Invoke(snapshot);

        private void OnOpenFolderClicked() => OpenFolderRequested?.Invoke();

        private void OnCloseClicked() => CloseRequested?.Invoke();
    }
}
