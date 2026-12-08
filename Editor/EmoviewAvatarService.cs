using System.Collections.Generic;
using UnityEngine;

namespace EmoviewTool
{
    public static class EmoviewAvatarService
    {
        private const string VrcAvatarDescriptorTypeName = "VRCAvatarDescriptor";

        // Reused so repeated OnGUI repaints allocate nothing.
        private static readonly List<Component> componentBuffer = new List<Component>();

        /// <summary>Detects a component whose type name contains VRCAvatarDescriptor without a hard VRChat SDK dependency.</summary>
        public static bool HasAvatarDescriptor(GameObject obj)
        {
            if (obj == null)
            {
                return false;
            }

            componentBuffer.Clear();
            obj.GetComponents(typeof(Component), componentBuffer);

            int count = componentBuffer.Count;
            for (int i = 0; i < count; i++)
            {
                Component component = componentBuffer[i];

                if (component != null && component.GetType().Name.Contains(VrcAvatarDescriptorTypeName))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Deactivates active GameObjects holding a VRCAvatarDescriptor, except the target. Returns the deactivated list for restoration.</summary>
        public static List<GameObject> HideOtherAvatars(GameObject currentTarget)
        {
            List<GameObject> hiddenList = new List<GameObject>();

            MonoBehaviour[] allComponents = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            int length = allComponents.Length;
            for (int i = 0; i < length; i++)
            {
                MonoBehaviour comp = allComponents[i];

                if (comp != null && comp.GetType().Name.Contains(VrcAvatarDescriptorTypeName))
                {
                    GameObject avatarObj = comp.gameObject;

                    if (avatarObj != currentTarget && avatarObj.activeSelf)
                    {
                        avatarObj.SetActive(false);
                        hiddenList.Add(avatarObj);
                    }
                }
            }

            return hiddenList;
        }

        /// <summary>Reactivates GameObjects previously hidden by HideOtherAvatars.</summary>
        public static void RestoreOtherAvatars(List<GameObject> hiddenList)
        {
            if (hiddenList == null)
            {
                return;
            }

            int count = hiddenList.Count;
            for (int i = 0; i < count; i++)
            {
                GameObject avatarObj = hiddenList[i];

                if (avatarObj != null)
                {
                    avatarObj.SetActive(true);
                }
            }
        }

        /// <summary>Instantiates a temporary clone of an avatar at a spawn position.</summary>
        public static GameObject CreateTempAvatar(GameObject srcAvatar, Vector3 spawnPos)
        {
            if (srcAvatar == null)
            {
                return null;
            }

            GameObject tempAvatar = Object.Instantiate(srcAvatar, spawnPos, Quaternion.identity);
            tempAvatar.name = $"{srcAvatar.name}_EmoviewTemp";
            tempAvatar.SetActive(true);

            return tempAvatar;
        }

        /// <summary>Destroys a temporary avatar immediately.</summary>
        public static void DestroyTempAvatar(GameObject tempAvatar)
        {
            if (tempAvatar != null)
            {
                Object.DestroyImmediate(tempAvatar);
            }
        }
    }
}
