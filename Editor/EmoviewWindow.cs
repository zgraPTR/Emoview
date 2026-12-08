using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EmoviewTool
{
    [Serializable]
    public class CaptureSettings
    {
        public GameObject TargetAvatar;
        public string AnimFolderPath = "Assets";
        public string ExportFolderPath = "Assets/Facial";
        public bool IsDebugMode = false;
    }

    public class EmoviewWindow : EditorWindow
    {
        private CaptureSettings settings = new CaptureSettings();

        [MenuItem("Tools/RRT/Emoview")]
        public static void ShowWindow()
        {
            GetWindow<EmoviewWindow>(false, "Emoview");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Emoview - Facial Capture Tool", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            GameObject selectedObj = (GameObject)EditorGUILayout.ObjectField("Target Avatar", settings.TargetAvatar, typeof(GameObject), true);
            if (selectedObj != null)
            {
                if (EmoviewAvatarService.HasAvatarDescriptor(selectedObj))
                {
                    settings.TargetAvatar = selectedObj;
                }
                else
                {
                    settings.TargetAvatar = null;
                    EditorGUILayout.HelpBox("Selected GameObject does not have a VRC Avatar Descriptor component.", MessageType.Warning);
                }
            }
            else
            {
                settings.TargetAvatar = null;
            }

            settings.AnimFolderPath = DrawFolderPathField("Anim Folder Path", settings.AnimFolderPath, "Select Animation Folder");
            settings.ExportFolderPath = DrawFolderPathField("Export Folder Path", settings.ExportFolderPath, "Select Export Folder");

            settings.IsDebugMode = EditorGUILayout.Toggle("Debug Mode", settings.IsDebugMode);

            EditorGUILayout.Space();

            bool isValidSettings = settings.TargetAvatar != null &&
                                   !string.IsNullOrEmpty(settings.AnimFolderPath) &&
                                   !string.IsNullOrEmpty(settings.ExportFolderPath);

            GUI.enabled = isValidSettings;
            if (GUILayout.Button("Run Capture Process", GUILayout.Height(30)))
            {
                RunCaptureProcess(settings);
            }
            GUI.enabled = true;
        }

        /// <summary>Runs the batch capture one clip per Editor frame so the progress window can repaint between clips.</summary>
        private void RunCaptureProcess(CaptureSettings settings)
        {
            List<FacialAnimData> animList = EmoviewAnimationService.GetAnimationClips(settings.AnimFolderPath);
            if (animList.Count == 0)
            {
                EditorUtility.DisplayDialog("Emoview", "No animation clips found in the specified folder.", "OK");
                return;
            }

            string finalExportFolderPath = Path.Combine(settings.ExportFolderPath, settings.TargetAvatar.name).Replace("\\", "/");
            if (!Directory.Exists(finalExportFolderPath))
            {
                Directory.CreateDirectory(finalExportFolderPath);
                AssetDatabase.Refresh();
            }

            EmoviewProgressWindow progressWindow = EmoviewProgressWindow.ShowProgress("Emoview Capture Progress");

            GameObject tempAvatar = null;
            Camera facialCamera = null;

            List<GameObject> hiddenAvatars = EmoviewAvatarService.HideOtherAvatars(settings.TargetAvatar);

            if (settings.TargetAvatar.activeSelf)
            {
                settings.TargetAvatar.SetActive(false);
                hiddenAvatars.Add(settings.TargetAvatar);
            }

            int currentIndex = 0;

            void ProcessNextStep()
            {
                try
                {
                    if (progressWindow == null || progressWindow.IsCanceled || currentIndex >= animList.Count)
                    {
                        FinishProcess();
                        return;
                    }

                    FacialAnimData animData = animList[currentIndex];
                    progressWindow.UpdateProgress(currentIndex + 1, animList.Count, animData.FileNameWithoutExtension);

                    tempAvatar = EmoviewAvatarService.CreateTempAvatar(settings.TargetAvatar, Vector3.zero);

                    if (facialCamera == null)
                    {
                        facialCamera = EmoviewCameraService.SetupFacialCamera(tempAvatar, settings.IsDebugMode);
                    }

                    AnimationMode.StartAnimationMode();
                    EmoviewAnimationService.SampleClipInCurrentMode(tempAvatar, animData.Clip);
                    EmoviewCameraService.UpdateCameraPosition(facialCamera, tempAvatar, settings.IsDebugMode);

                    string outputPath = Path.Combine(finalExportFolderPath, $"{animData.FileNameWithoutExtension}.png");
                    EmoviewCaptureService.CaptureToPng(facialCamera, outputPath, 512, 512);

                    AnimationMode.StopAnimationMode();
                    EmoviewAvatarService.DestroyTempAvatar(tempAvatar);
                    tempAvatar = null;

                    currentIndex++;
                    EditorApplication.delayCall += ProcessNextStep;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Emoview] Error during capture process: {ex.Message}\n{ex.StackTrace}");
                    EditorUtility.DisplayDialog("Emoview", $"An error occurred during capture:\n{ex.Message}", "OK");
                    FinishProcess();
                }
            }

            void FinishProcess()
            {
                EditorApplication.delayCall -= ProcessNextStep;

                AnimationMode.StopAnimationMode();
                EmoviewAvatarService.RestoreOtherAvatars(hiddenAvatars);

                if (!settings.IsDebugMode)
                {
                    if (facialCamera != null)
                    {
                        EmoviewCameraService.DestroyCamera(facialCamera);
                        facialCamera = null;
                    }
                    if (tempAvatar != null)
                    {
                        EmoviewAvatarService.DestroyTempAvatar(tempAvatar);
                        tempAvatar = null;
                    }
                }

                if (progressWindow != null)
                {
                    progressWindow.Close();
                }

                AssetDatabase.Refresh();

                if (currentIndex >= animList.Count)
                {
                    EditorUtility.DisplayDialog("Emoview", $"Batch capture completed successfully!\nSaved to: {finalExportFolderPath}", "OK");
                }
            }

            EditorApplication.delayCall += ProcessNextStep;
        }

        /// <summary>Draws one folder-path row with its Browse button.</summary>
        private string DrawFolderPathField(string label, string currentPath, string dialogTitle)
        {
            EditorGUILayout.BeginHorizontal();
            string pathValue = EditorGUILayout.TextField(label, currentPath);
            if (GUILayout.Button("Browse", GUILayout.Width(60)))
            {
                string path = EditorUtility.OpenFolderPanel(dialogTitle, "Assets", "");
                if (!string.IsNullOrEmpty(path))
                {
                    pathValue = GetRelativePath(path);
                }
            }
            EditorGUILayout.EndHorizontal();
            return pathValue;
        }

        /// <summary>Converts an absolute disk path to a project-relative Assets path; returns the input when it is outside the project.</summary>
        private string GetRelativePath(string absolutePath)
        {
            string normalizedPath = absolutePath.Replace("\\", "/");
            string normalizedDataPath = Application.dataPath.Replace("\\", "/");

            if (normalizedPath.StartsWith(normalizedDataPath, StringComparison.OrdinalIgnoreCase))
            {
                return "Assets" + normalizedPath.Substring(normalizedDataPath.Length);
            }

            return absolutePath;
        }
    }
}
