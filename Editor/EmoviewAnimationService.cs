using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EmoviewTool
{
    public static class EmoviewAnimationService
    {
        /// <summary>Retrieves all AnimationClip assets under a folder path.</summary>
        public static List<FacialAnimData> GetAnimationClips(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath))
            {
                return new List<FacialAnimData>();
            }

            string trimmedPath = folderPath.TrimEnd('/', '\\');
            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { trimmedPath });
            List<FacialAnimData> animList = new List<FacialAnimData>(guids.Length);

            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);

                if (clip != null)
                {
                    animList.Add(new FacialAnimData
                    {
                        AssetPath = assetPath,
                        FileNameWithoutExtension = Path.GetFileNameWithoutExtension(assetPath),
                        Clip = clip
                    });
                }
            }

            return animList;
        }

        /// <summary>Samples a clip at time 0 inside AnimationMode and applies the result immediately.</summary>
        public static void SampleClipInCurrentMode(GameObject avatar, AnimationClip clip)
        {
            if (avatar == null || clip == null)
            {
                return;
            }

            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(avatar, clip, 0f);
            AnimationMode.EndSampling();

            if (avatar.TryGetComponent(out Animator animator))
            {
                animator.Update(0f);
            }

            Physics.SyncTransforms();
        }
    }
}
