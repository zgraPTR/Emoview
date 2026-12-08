using UnityEngine;

namespace EmoviewTool
{
    /// <summary>DTO holding asset path metadata and clip reference for a facial AnimationClip.</summary>
    public class FacialAnimData
    {
        public string AssetPath;
        public string FileNameWithoutExtension;
        public AnimationClip Clip;
    }
}
