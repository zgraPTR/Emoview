using System.Collections.Generic;
using UnityEngine;

namespace EmoviewTool
{
    public static class EmoviewCameraService
    {
        // Fraction of the square frame the face should fill.
        private const float TargetOccupancy = 0.90f;
        private const float MinDistance = 0.10f;
        private const float MaxDistance = 3.0f;

        // Face box bounds from rig landmarks: the highest non-cosmetic object under the Head bone,
        // down to the chin landmark or the Neck position. Landmarks measure the rig instead of
        // assuming anatomy, so head size and head-body proportion come from the avatar itself.
        // The landmark values themselves are capped, so the box centre and the box size always agree.
        private const float MaxHairlineAboveHeadBone = 0.13f;
        private const float MaxChinDropBelowHeadBone = 0.07f;
        private const float MaxChinAboveHeadBone = 0.02f;
        private const float MinFaceBoxHeight = 0.07f;
        private const float MinFaceWidth = 0.04f;
        private const float MaxFaceWidth = 0.12f;
        // Used only when the rig has no usable landmark.
        private const float FallbackHairline = 0.10f;
        private const float FallbackChinDrop = 0.05f;

        // Renderer belongs to the head region when its bounds centre is near the Head bone.
        private const float HeadRegionWindow = 0.40f;

        // Reused across the batch capture loop so per-clip calls allocate nothing.
        private static readonly List<Transform> childBuffer = new List<Transform>();
        private static readonly List<SkinnedMeshRenderer> rendererBuffer = new List<SkinnedMeshRenderer>();
        // Membership of rendererBuffer, resolved once per face-box build and read by the measurement pass.
        private static readonly List<bool> headMembershipBuffer = new List<bool>();

        /// <summary>Creates and configures a camera framed for an avatar's face.</summary>
        public static Camera SetupFacialCamera(GameObject avatar, bool isDebugMode)
        {
            GameObject cameraObj = new GameObject(isDebugMode ? "EmoviewFacialCamera_Debug" : "EmoviewFacialCamera");
            Camera camera = cameraObj.AddComponent<Camera>();

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.white;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 100f;
            camera.fieldOfView = 20f;

            UpdateCameraPosition(camera, avatar, isDebugMode);

            return camera;
        }

        /// <summary>Positions the camera so the whole face fills TargetOccupancy of the square frame.</summary>
        public static void UpdateCameraPosition(Camera camera, GameObject avatar, bool logDebug = false)
        {
            if (camera == null || avatar == null)
            {
                return;
            }

            Animator animator = avatar.GetComponent<Animator>();
            Transform headBone = GetHeadBoneTransform(avatar, animator);
            Quaternion headRotation = headBone.rotation;

            CalculateFaceBox(headBone, avatar, animator, out Vector3 faceCenter, out float dominantExtent, logDebug);

            // Frame extent at distance d is 2 * d * tan(halfFov). The dominant face extent must equal
            // TargetOccupancy of that extent, so the face plane sits at
            // d = dominant / (2 * tan(halfFov) * TargetOccupancy).
            float halfFovRad = camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float distance = dominantExtent / (2f * Mathf.Tan(halfFovRad) * TargetOccupancy);
            distance = Mathf.Clamp(distance, MinDistance, MaxDistance);

            camera.transform.position = faceCenter + (headRotation * Vector3.forward * distance);
            camera.transform.LookAt(faceCenter, headRotation * Vector3.up);

            if (logDebug)
            {
                Debug.Log($"[Emoview] distance={distance:F3} frameExtent={(2f * distance * Mathf.Tan(halfFovRad)):F3}");
            }
        }

        /// <summary>Returns the Head bone, or the avatar root when no head can be resolved.</summary>
        private static Transform GetHeadBoneTransform(GameObject avatar, Animator animator)
        {
            Transform head = FindBoneTransform(avatar, animator, HumanBodyBones.Head, "Head");
            return head != null ? head : avatar.transform;
        }

        /// <summary>
        /// Builds the face box from rig landmarks in the head's own frame (y up, z forward, origin at
        /// the Head bone): the highest object under the Head bone as the upper bound, the Neck position
        /// as the lower bound, both capped to a plausible face region. The width is measured from the
        /// head geometry's front half.
        /// </summary>
        private static void CalculateFaceBox(Transform headBone, GameObject avatar, Animator animator, out Vector3 faceCenter, out float dominantExtent, bool logDebug)
        {
            childBuffer.Clear();
            headBone.GetComponentsInChildren(true, childBuffer);

            float topLocalY = 0f;
            string topName = null;

            int childCount = childBuffer.Count;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = childBuffer[i];
                if (child == null)
                {
                    continue;
                }

                float localY = headBone.InverseTransformPoint(child.position).y;
                if (localY > topLocalY)
                {
                    topLocalY = localY;
                    topName = child.name;
                }
            }

            if (topLocalY <= 0f)
            {
                topLocalY = FallbackHairline;
                topName = "fallback";
            }

            Transform lowerLandmark = FindBoneTransform(avatar, animator, HumanBodyBones.Neck, "Neck") ?? FindDescendantByName(avatar, "Neck");

            float rawTopLocalY = topLocalY;
            float rawBottomLocalY = lowerLandmark != null
                ? headBone.InverseTransformPoint(lowerLandmark.position).y
                : -FallbackChinDrop;

            // Cap each bound on its own so the box centre agrees with the box size. Without the caps,
            // one tall bone or a Neck landmark far below the chin would shift the centre away from the face.
            topLocalY = Mathf.Min(topLocalY, MaxHairlineAboveHeadBone);
            float bottomLocalY = Mathf.Clamp(rawBottomLocalY, -MaxChinDropBelowHeadBone, MaxChinAboveHeadBone);

            if (topLocalY - bottomLocalY < MinFaceBoxHeight)
            {
                bottomLocalY = topLocalY - MinFaceBoxHeight;
            }

            rendererBuffer.Clear();
            avatar.GetComponentsInChildren(true, rendererBuffer);
            ResolveHeadMembership(headBone);

            float faceHeight = topLocalY - bottomLocalY;
            MeasureFaceGeometry(headBone, out float faceWidth, out float facePlaneZ);
            faceWidth = Mathf.Clamp(Mathf.Min(faceWidth, faceHeight), MinFaceWidth, MaxFaceWidth);

            dominantExtent = Mathf.Max(faceHeight, faceWidth);
            faceCenter = headBone.TransformPoint(new Vector3(0f, (topLocalY + bottomLocalY) * 0.5f, facePlaneZ));

            if (logDebug)
            {
                Debug.Log($"[Emoview] face box: top={topLocalY:F3} raw={rawTopLocalY:F3} ({topName}) bottom={bottomLocalY:F3} raw={rawBottomLocalY:F3} ({(lowerLandmark != null ? lowerLandmark.name : "fallback")}) height={faceHeight:F3} width={faceWidth:F3} planeZ={facePlaneZ:F3}");
            }
        }

        /// <summary>
        /// Resolves head membership per renderer once: the head's own subtree when it has one, otherwise
        /// the bounds window. The result is cached so the measurement pass does not re-evaluate it.
        /// </summary>
        private static void ResolveHeadMembership(Transform headBone)
        {
            headMembershipBuffer.Clear();

            int rendererCount = rendererBuffer.Count;
            bool headSubtreeFound = false;
            for (int i = 0; i < rendererCount; i++)
            {
                SkinnedMeshRenderer smr = rendererBuffer[i];
                if (smr != null && smr.sharedMesh != null && smr.transform.IsChildOf(headBone))
                {
                    headSubtreeFound = true;
                    break;
                }
            }

            for (int i = 0; i < rendererCount; i++)
            {
                SkinnedMeshRenderer smr = rendererBuffer[i];
                if (smr == null || smr.sharedMesh == null)
                {
                    headMembershipBuffer.Add(false);
                    continue;
                }

                if (headSubtreeFound)
                {
                    headMembershipBuffer.Add(smr.transform.IsChildOf(headBone));
                }
                else
                {
                    headMembershipBuffer.Add(Mathf.Abs(smr.bounds.center.y - headBone.position.y) <= HeadRegionWindow);
                }
            }
        }

        /// <summary>
        /// Measures the front-half width (hair capped out) and the face plane depth in one pass over the
        /// cached membership, so each renderer's bounds are transformed once.
        /// </summary>
        private static void MeasureFaceGeometry(Transform headBone, out float faceWidth, out float facePlaneZ)
        {
            Vector3 frontMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 frontMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            float sum = 0f;
            int used = 0;

            int rendererCount = rendererBuffer.Count;
            for (int i = 0; i < rendererCount; i++)
            {
                if (!headMembershipBuffer[i])
                {
                    continue;
                }

                Bounds bounds = rendererBuffer[i].bounds;
                float localZ = headBone.InverseTransformPoint(bounds.center).z;

                AccumulateLocalCorners(headBone, bounds, ref frontMin, ref frontMax, localZ);
                sum += Mathf.Max(0f, localZ);
                used++;
            }

            faceWidth = frontMax.x <= frontMin.x ? MinFaceWidth : frontMax.x - frontMin.x;
            facePlaneZ = used > 0 ? sum / used : 0f;
        }

        /// <summary>Union of a world-space bounds in the head's own orientation, keeping corners at or in front of minZ.</summary>
        private static void AccumulateLocalCorners(Transform headBone, Bounds bounds, ref Vector3 min, ref Vector3 max, float minZ)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                    (i & 4) == 0 ? bounds.min.z : bounds.max.z);

                Vector3 local = headBone.InverseTransformPoint(corner);
                if (local.z < minZ)
                {
                    continue;
                }

                if (local.x < min.x)
                {
                    min.x = local.x;
                }
                if (local.y < min.y)
                {
                    min.y = local.y;
                }
                if (local.z < min.z)
                {
                    min.z = local.z;
                }
                if (local.x > max.x)
                {
                    max.x = local.x;
                }
                if (local.y > max.y)
                {
                    max.y = local.y;
                }
                if (local.z > max.z)
                {
                    max.z = local.z;
                }
            }
        }

        /// <summary>Resolves a bone through the Animator humanoid map, then by direct child name.</summary>
        private static Transform FindBoneTransform(GameObject avatar, Animator animator, HumanBodyBones boneType, string fallbackName)
        {
            if (animator != null)
            {
                Transform bone = animator.GetBoneTransform(boneType);
                if (bone != null)
                {
                    return bone;
                }
            }

            return avatar.transform.Find(fallbackName);
        }

        /// <summary>Searches the whole avatar hierarchy for an object with the given name.</summary>
        private static Transform FindDescendantByName(GameObject avatar, string name)
        {
            childBuffer.Clear();
            avatar.GetComponentsInChildren(true, childBuffer);

            int childCount = childBuffer.Count;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = childBuffer[i];
                if (child != null && child.name == name)
                {
                    return child;
                }
            }

            return null;
        }

        /// <summary>Destroys the camera's GameObject immediately.</summary>
        public static void DestroyCamera(Camera camera)
        {
            if (camera != null)
            {
                Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
