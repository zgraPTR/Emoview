using UnityEditor;
using UnityEngine;

namespace EmoviewTool
{
    public class EmoviewProgressWindow : EditorWindow
    {
        public string CurrentItemName { get; set; } = string.Empty;
        public int CurrentStep { get; set; }
        public int TotalSteps { get; set; }
        public bool IsCanceled { get; private set; }

        /// <summary>Shows or focuses the fixed-size utility progress window.</summary>
        public static EmoviewProgressWindow ShowProgress(string title)
        {
            EmoviewProgressWindow window = GetWindow<EmoviewProgressWindow>(true, title, true);

            Vector2 windowSize = new Vector2(400, 120);
            window.minSize = windowSize;
            window.maxSize = windowSize;

            window.ShowUtility();

            return window;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Processing Facial Capture...", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            float progress = TotalSteps > 0 ? Mathf.Clamp01((float)CurrentStep / TotalSteps) : 0f;
            Rect progressRect = EditorGUILayout.GetControlRect(false, 20);

            EditorGUI.ProgressBar(progressRect, progress, $"{CurrentStep} / {TotalSteps} - {CurrentItemName}");

            EditorGUILayout.Space(10);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Cancel", GUILayout.Width(100), GUILayout.Height(25)))
            {
                IsCanceled = true;
            }

            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Updates step state and repaints the window.</summary>
        public void UpdateProgress(int currentStep, int totalSteps, string itemName)
        {
            CurrentStep = currentStep;
            TotalSteps = totalSteps;
            CurrentItemName = itemName ?? string.Empty;

            Repaint();
        }
    }
}
