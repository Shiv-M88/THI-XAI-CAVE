using System;
using UnityEngine;
using UnityEngine.UI;

namespace XaiCave.Core
{
    // After each trial, shows a "how safe did you feel?" prompt and reads a 1-7
    // rating from the number keys. The rating is sent out via GameEvents.
    public sealed class TrustProbe : MonoBehaviour
    {
        [SerializeField, Tooltip("Panel root, disabled between probes.")]
        private GameObject panel;

        [SerializeField] private Text promptText;

        private Action onAnswered;

        public bool IsActive { get; private set; }

        private void Awake()
        {
            if (promptText != null)
            {
                promptText.text = "How safe did you feel? (1 = not at all, 7 = very safe)";
            }
            Hide();
        }

        public void Show(Action answeredCallback)
        {
            onAnswered = answeredCallback;
            IsActive = true;
            if (panel != null) panel.SetActive(true);
        }

        public void Hide()
        {
            IsActive = false;
            if (panel != null) panel.SetActive(false);
        }

        private void Update()
        {
            if (!IsActive) return;

            for (int rating = 1; rating <= 7; rating++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0 + rating) || Input.GetKeyDown(KeyCode.Keypad0 + rating))
                {
                    Answer(rating);
                    return;
                }
            }
        }

        public void Answer(int rating)
        {
            GameEvents.RaiseTrustRating(rating);
            Hide();
            onAnswered?.Invoke();
        }
    }
}
