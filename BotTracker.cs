using System.Collections.Generic;
using EFT;
using UnityEngine;

namespace CodNameplates
{
    internal struct DetectionParams
    {
        public Vector3 EyePos;
        public Vector3 CamFwd;
        public bool IsAiming;
        public float PrimaryMaxDist;
        public bool OuterPureCylinder;
        public float OuterTanHalf;
        public float OuterMaxRadius;
        public bool InnerPureCylinder;
        public float InnerTanHalf;
        public float InnerMaxRadius;
        public bool LongRangeEnabled;
        public float LongRangeMaxDist;
        public float LongRangeTanHalf;
        public float LongRangeMaxRadius;
        public int LosMask;
    }

    internal sealed class BotTracker
    {
        private static readonly HashSet<string> CoreBoneNames = new()
        {
            "HumanHead",
            "HumanNeck",
            "HumanSpine3",
            "HumanSpine2",
            "HumanSpine1",
            "HumanPelvis"
        };

        private static readonly HashSet<string> LimbBoneNames = new()
        {
            "HumanLUpperarm",
            "HumanLForearm1",
            "HumanLPalm",
            "HumanRUpperarm",
            "HumanRForearm1",
            "HumanRPalm",
            "HumanLThigh1",
            "HumanLThigh2",
            "HumanLCalf",
            "HumanLFoot",
            "HumanRThigh1",
            "HumanRThigh2",
            "HumanRCalf",
            "HumanRFoot"
        };

        private static readonly HashSet<string> AnchorBoneNames = new()
        {
            "HumanHead",
            "HumanSpine3",
            "HumanPelvis",
            "HumanLCollarbone",
            "HumanRCollarbone",
            "HumanLFoot",
            "HumanRFoot"
        };

        internal readonly Player Player;
        internal readonly BotCategory Category;
        internal string DisplayName;

        private readonly Transform[] _coreBones;
        private readonly Transform[] _limbBones;
        private readonly Transform[] _anchorBones;
        private readonly Transform _headBone;
        private readonly Transform _pelvisBone;
        private readonly Transform _spine3Bone;
        private readonly Transform _leftShoulderBone;
        private readonly Transform _rightShoulderBone;

        internal bool HitInnerCone;
        internal bool HitOuterCore;
        internal bool HitLongRangeAds;
        internal bool HasVisibleLos;
        internal float CoreVisibleTime;
        internal float InnerVisibleTime;
        internal float LongRangeVisibleTime;
        internal bool IsRevealed;
        internal float Alpha;
        internal float LastVisibleTime;
        internal Vector3 LastAnchorWorldPos;
        internal float LastDistance;
        internal float NextLosCheckTime;

        internal BotTracker(Player player, Player mainPlayer, float initialCheckDelay)
        {
            Player = player;
            Category = BotClassifier.Classify(player, mainPlayer);
            DisplayName = BotClassifier.GetDisplayName(player);
            NextLosCheckTime = Time.unscaledTime + initialCheckDelay;

            ResolveBones(
                player,
                out _coreBones,
                out _limbBones,
                out _anchorBones,
                out _headBone,
                out _pelvisBone,
                out _spine3Bone,
                out _leftShoulderBone,
                out _rightShoulderBone);
        }

        internal bool IsValid()
        {
            return Player != null && Player.Transform != null && Player.HealthController != null && Player.HealthController.IsAlive;
        }

        internal void EvaluateVisibility(in DetectionParams p)
        {
            HitInnerCone = false;
            HitOuterCore = false;
            HitLongRangeAds = false;
            HasVisibleLos = false;

            if (Player == null || Player.Transform == null)
                return;

            Vector3 basePos = Player.Transform.position;
            Vector3 approxCenter = basePos + Vector3.up * 0.9f;
            Vector3 toCenter = approxCenter - p.EyePos;
            float centerDistSq = toCenter.sqrMagnitude;
            float centerDist = Mathf.Sqrt(centerDistSq);
            LastDistance = centerDist;

            float centerZ = Vector3.Dot(toCenter, p.CamFwd);
            if (centerZ < -2.5f)
                return;

            bool canLongRange = p.IsAiming && p.LongRangeEnabled;
            float hardMaxDist = canLongRange ? Mathf.Max(p.PrimaryMaxDist, p.LongRangeMaxDist) : p.PrimaryMaxDist;
            bool withinDetectionBounds = centerDist <= hardMaxDist + 2.5f;

            // Generous lateral prefilter to avoid cone bone iteration/raycasts for distant off-axis bots
            if (withinDetectionBounds && centerZ > 0.05f)
            {
                float centerPerpSq = Mathf.Max(0f, centerDistSq - centerZ * centerZ);
                if (centerDist > p.PrimaryMaxDist + 2.5f)
                {
                    if (!canLongRange)
                    {
                        withinDetectionBounds = false;
                    }
                    else
                    {
                        float lrAllowed = AllowedRadius(centerZ, false, p.LongRangeTanHalf, p.LongRangeMaxRadius) + 2.5f;
                        if (centerPerpSq > lrAllowed * lrAllowed)
                            withinDetectionBounds = false;
                    }
                }
                else if (!(p.OuterPureCylinder && p.OuterMaxRadius <= 0f))
                {
                    float outerAllowed = AllowedRadius(centerZ, p.OuterPureCylinder, p.OuterTanHalf, p.OuterMaxRadius) + 2.5f;
                    if (centerPerpSq > outerAllowed * outerAllowed)
                        withinDetectionBounds = false;
                }
            }

            if (withinDetectionBounds)
            {
                // Path A: Standard primary range (Hipfire or ADS)
                if (centerDist <= p.PrimaryMaxDist + 2.5f)
                {
                    for (int i = 0; i < _coreBones.Length; i++)
                    {
                        Transform bone = _coreBones[i];
                        if (bone == null)
                            continue;

                        Vector3 pos = bone.position;
                        Vector3 dir = pos - p.EyePos;
                        float distSq = dir.sqrMagnitude;
                        if (distSq > p.PrimaryMaxDist * p.PrimaryMaxDist || distSq < 0.0025f)
                            continue;

                        float z = Vector3.Dot(dir, p.CamFwd);
                        if (!IsInsideConeOrCylinder(distSq, z, p.OuterPureCylinder, p.OuterTanHalf, p.OuterMaxRadius))
                            continue;

                        if (!HasLineOfSight(p.EyePos, pos, p.LosMask))
                            continue;

                        HasVisibleLos = true;
                        HitOuterCore = true;
                        if (IsInsideConeOrCylinder(distSq, z, p.InnerPureCylinder, p.InnerTanHalf, p.InnerMaxRadius))
                        {
                            HitInnerCone = true;
                            return;
                        }

                        if (IsRevealed)
                            return;
                    }

                    if (!HitInnerCone)
                    {
                        for (int i = 0; i < _limbBones.Length; i++)
                        {
                            Transform bone = _limbBones[i];
                            if (bone == null)
                                continue;

                            Vector3 pos = bone.position;
                            Vector3 dir = pos - p.EyePos;
                            float distSq = dir.sqrMagnitude;
                            if (distSq > p.PrimaryMaxDist * p.PrimaryMaxDist || distSq < 0.0025f)
                                continue;

                            float z = Vector3.Dot(dir, p.CamFwd);
                            if (!IsInsideConeOrCylinder(distSq, z, p.InnerPureCylinder, p.InnerTanHalf, p.InnerMaxRadius))
                                continue;

                            if (!HasLineOfSight(p.EyePos, pos, p.LosMask))
                                continue;

                            HasVisibleLos = true;
                            HitInnerCone = true;
                            return;
                        }
                    }
                }

                // Path B: Long-range sniper ADS direct-aim narrow cone/cylinder
                if (canLongRange && !HitInnerCone && !HitOuterCore && centerDist <= p.LongRangeMaxDist + 2.5f)
                {
                    float maxDistSq = p.LongRangeMaxDist * p.LongRangeMaxDist;
                    if (CheckLongRangeBones(_coreBones, p, maxDistSq) || CheckLongRangeBones(_limbBones, p, maxDistSq))
                    {
                        HasVisibleLos = true;
                        HitLongRangeAds = true;
                    }
                }
            }

            if (IsRevealed && !HasVisibleLos && !Plugin.TrackBehindCoverDuringFade.Value && centerZ > -0.5f)
                HasVisibleLos = CheckAnyVisibleBone(in p);
        }

        internal void TickState(float dt, float now)
        {
            if (HitInnerCone)
            {
                InnerVisibleTime += dt;
                if (InnerVisibleTime >= Plugin.InnerRevealDelay.Value)
                    IsRevealed = true;
            }
            else
            {
                InnerVisibleTime = 0f;
            }

            if (HitOuterCore)
            {
                CoreVisibleTime += dt;
                if (CoreVisibleTime >= Plugin.CoreRevealDelay.Value)
                    IsRevealed = true;
            }
            else
            {
                CoreVisibleTime = 0f;
            }

            if (HitLongRangeAds)
            {
                LongRangeVisibleTime += dt;
                if (LongRangeVisibleTime >= Plugin.LongRangeRevealDelay.Value)
                    IsRevealed = true;
            }
            else
            {
                LongRangeVisibleTime = 0f;
            }

            bool qualifiesNow = HitInnerCone || HitOuterCore || HitLongRangeAds;
            if (IsRevealed && qualifiesNow)
            {
                LastVisibleTime = now;
                LastAnchorWorldPos = ComputeAnchorWorldPos(Plugin.VerticalOffsetMeters.Value);

                float fadeIn = Plugin.FadeInDuration.Value;
                if (fadeIn <= 0.001f)
                    Alpha = 1f;
                else
                    Alpha = Mathf.MoveTowards(Alpha, 1f, dt / fadeIn);
            }
            else if (IsRevealed)
            {
                if (HasVisibleLos || Plugin.TrackBehindCoverDuringFade.Value)
                    LastAnchorWorldPos = ComputeAnchorWorldPos(Plugin.VerticalOffsetMeters.Value);

                float fadeOut = Plugin.FadeOutDuration.Value;
                if (fadeOut <= 0.001f)
                {
                    Alpha = 0f;
                    IsRevealed = false;
                }
                else
                {
                    Alpha = Mathf.Clamp01(1f - (now - LastVisibleTime) / fadeOut);
                    if (Alpha <= 0.001f)
                    {
                        Alpha = 0f;
                        IsRevealed = false;
                    }
                }
            }
        }

        internal Vector3 ComputeAnchorWorldPos(float verticalOffset)
        {
            bool isProne = _headBone != null && _pelvisBone != null
                && Mathf.Abs(_headBone.position.y - _pelvisBone.position.y) <= 0.35f;

            if (!isProne)
            {
                if (_headBone != null)
                    return _headBone.position + Vector3.up * verticalOffset;

                return ComputeBoundsCenterAnchor(verticalOffset);
            }

            switch (Plugin.ProneAnchor.Value)
            {
                case ProneAnchorMode.Head:
                    if (_headBone != null)
                        return _headBone.position + Vector3.up * verticalOffset;
                    return ComputeBoundsCenterAnchor(verticalOffset);

                case ProneAnchorMode.Shoulders:
                    return ComputeShouldersAnchor(verticalOffset);

                default:
                    return ComputeBoundsCenterAnchor(verticalOffset);
            }
        }

        internal void HideImmediately()
        {
            HitInnerCone = false;
            HitOuterCore = false;
            HitLongRangeAds = false;
            HasVisibleLos = false;
            CoreVisibleTime = 0f;
            InnerVisibleTime = 0f;
            LongRangeVisibleTime = 0f;
            IsRevealed = false;
            Alpha = 0f;
        }

        private Vector3 ComputeShouldersAnchor(float verticalOffset)
        {
            bool hasL = _leftShoulderBone != null;
            bool hasR = _rightShoulderBone != null;
            if (hasL && hasR)
            {
                Vector3 mid = (_leftShoulderBone.position + _rightShoulderBone.position) * 0.5f;
                float topY = _spine3Bone != null ? Mathf.Max(mid.y, _spine3Bone.position.y) : mid.y;
                return new Vector3(mid.x, topY + verticalOffset, mid.z);
            }

            if (hasL) return _leftShoulderBone.position + Vector3.up * verticalOffset;
            if (hasR) return _rightShoulderBone.position + Vector3.up * verticalOffset;
            if (_spine3Bone != null) return _spine3Bone.position + Vector3.up * verticalOffset;
            if (_headBone != null) return _headBone.position + Vector3.up * verticalOffset;

            return ComputeBoundsCenterAnchor(verticalOffset);
        }

        private Vector3 ComputeBoundsCenterAnchor(float verticalOffset)
        {
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            float maxY = float.MinValue;
            int valid = 0;

            for (int i = 0; i < _anchorBones.Length; i++)
            {
                Transform t = _anchorBones[i];
                if (t == null)
                    continue;

                Vector3 p = t.position;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.z < minZ) minZ = p.z;
                if (p.z > maxZ) maxZ = p.z;
                if (p.y > maxY) maxY = p.y;
                valid++;
            }

            if (valid > 0)
                return new Vector3((minX + maxX) * 0.5f, maxY + verticalOffset, (minZ + maxZ) * 0.5f);

            if (Player != null && Player.Transform != null)
                return Player.Transform.position + Vector3.up * (1.7f + verticalOffset);

            return LastAnchorWorldPos;
        }

        private bool CheckAnyVisibleBone(in DetectionParams p)
        {
            if (_headBone != null && HasForwardLos(_headBone.position, p.EyePos, p.CamFwd, p.LosMask))
                return true;

            for (int i = 0; i < _coreBones.Length; i++)
            {
                Transform bone = _coreBones[i];
                if (bone != null && bone != _headBone && HasForwardLos(bone.position, p.EyePos, p.CamFwd, p.LosMask))
                    return true;
            }

            for (int i = 0; i < _limbBones.Length; i++)
            {
                Transform bone = _limbBones[i];
                if (bone != null && HasForwardLos(bone.position, p.EyePos, p.CamFwd, p.LosMask))
                    return true;
            }

            return false;
        }

        private static bool HasForwardLos(Vector3 targetPos, Vector3 eyePos, Vector3 camFwd, int losMask)
        {
            Vector3 dir = targetPos - eyePos;
            return dir.sqrMagnitude >= 0.0025f
                && Vector3.Dot(dir, camFwd) > 0.05f
                && HasLineOfSight(eyePos, targetPos, losMask);
        }

        private static bool CheckLongRangeBones(Transform[] bones, in DetectionParams p, float maxDistSq)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                if (bone == null)
                    continue;

                Vector3 pos = bone.position;
                Vector3 dir = pos - p.EyePos;
                float distSq = dir.sqrMagnitude;
                if (distSq > maxDistSq || distSq < 0.0025f)
                    continue;

                float z = Vector3.Dot(dir, p.CamFwd);
                if (!IsInsideConeOrCylinder(distSq, z, false, p.LongRangeTanHalf, p.LongRangeMaxRadius))
                    continue;

                if (!HasLineOfSight(p.EyePos, pos, p.LosMask))
                    continue;

                return true;
            }

            return false;
        }

        private static float AllowedRadius(float z, bool pureCylinder, float tanHalf, float maxRadius)
        {
            if (pureCylinder)
                return maxRadius > 0f ? maxRadius : 1000f;

            float coneR = z * tanHalf;
            return maxRadius > 0f ? Mathf.Min(coneR, maxRadius) : coneR;
        }

        private static bool IsInsideConeOrCylinder(float distSq, float z, bool pureCylinder, float tanHalf, float maxRadius)
        {
            if (z <= 0.05f)
                return false;

            float allowedR = AllowedRadius(z, pureCylinder, tanHalf, maxRadius);
            float perpSq = Mathf.Max(0f, distSq - z * z);
            return perpSq <= allowedR * allowedR;
        }

        private static bool HasLineOfSight(Vector3 from, Vector3 to, int mask)
        {
            return !Physics.Linecast(from, to, mask, QueryTriggerInteraction.Ignore);
        }

        private static void ResolveBones(
            Player player,
            out Transform[] core,
            out Transform[] limbs,
            out Transform[] anchor,
            out Transform headBone,
            out Transform pelvisBone,
            out Transform spine3Bone,
            out Transform leftShoulderBone,
            out Transform rightShoulderBone)
        {
            var coreList = new List<Transform>(6);
            var limbList = new List<Transform>(14);
            var anchorList = new List<Transform>(7);
            var seen = new HashSet<Transform>();

            headBone = null;
            pelvisBone = null;
            spine3Bone = null;
            leftShoulderBone = null;
            rightShoulderBone = null;

            PlayerBones pb = player.PlayerBones;
            if (pb != null)
            {
                Transform root = pb.RootJoint;
                if (root != null)
                {
                    CollectRecursive(
                        root,
                        coreList,
                        limbList,
                        anchorList,
                        seen,
                        ref headBone,
                        ref pelvisBone,
                        ref spine3Bone,
                        ref leftShoulderBone,
                        ref rightShoulderBone);
                }

                // Fallback to direct PlayerBones properties for any missing bones
                if (headBone == null) headBone = pb.Head?.Original;
                if (pelvisBone == null) pelvisBone = pb.Pelvis?.Original;
                if (spine3Bone == null) spine3Bone = pb.Spine3?.Original;
                if (leftShoulderBone == null) leftShoulderBone = pb.LeftShoulder?.Original;
                if (rightShoulderBone == null) rightShoulderBone = pb.RightShoulder?.Original;

                if (coreList.Count < 4)
                {
                    AddIfMissing(pb.Head?.Original, coreList, seen);
                    AddIfMissing(pb.Neck, coreList, seen);
                    AddIfMissing(pb.Spine3?.Original, coreList, seen);
                    AddIfMissing(pb.Ribcage?.Original, coreList, seen);
                    AddIfMissing(pb.Spine1, coreList, seen);
                    AddIfMissing(pb.Pelvis?.Original, coreList, seen);
                }

                if (limbList.Count < 6)
                {
                    AddIfMissing(pb.LeftShoulder?.Original, limbList, seen);
                    AddIfMissing(pb.RightShoulder?.Original, limbList, seen);
                    AddIfMissing(pb.LeftPalm, limbList, seen);
                    AddIfMissing(pb.RightPalm, limbList, seen);
                    AddIfMissing(pb.LeftThigh1?.Original, limbList, seen);
                    AddIfMissing(pb.RightThigh1?.Original, limbList, seen);
                    AddIfMissing(pb.LeftThigh2?.Original, limbList, seen);
                    AddIfMissing(pb.RightThigh2?.Original, limbList, seen);
                }

                if (anchorList.Count < 3)
                {
                    AddUnique(pb.Head?.Original, anchorList);
                    AddUnique(pb.Spine3?.Original, anchorList);
                    AddUnique(pb.Pelvis?.Original, anchorList);
                    AddUnique(pb.LeftShoulder?.Original, anchorList);
                    AddUnique(pb.RightShoulder?.Original, anchorList);
                }
            }

            core = coreList.ToArray();
            limbs = limbList.ToArray();
            anchor = anchorList.ToArray();
        }

        private static void CollectRecursive(
            Transform node,
            List<Transform> coreList,
            List<Transform> limbList,
            List<Transform> anchorList,
            HashSet<Transform> seen,
            ref Transform headBone,
            ref Transform pelvisBone,
            ref Transform spine3Bone,
            ref Transform leftShoulderBone,
            ref Transform rightShoulderBone)
        {
            string name = node.name;
            if (!string.IsNullOrEmpty(name))
            {
                if (CoreBoneNames.Contains(name))
                    AddIfMissing(node, coreList, seen);
                else if (LimbBoneNames.Contains(name))
                    AddIfMissing(node, limbList, seen);

                if (AnchorBoneNames.Contains(name))
                    AddUnique(node, anchorList);

                if (headBone == null && name == "HumanHead") headBone = node;
                else if (pelvisBone == null && name == "HumanPelvis") pelvisBone = node;
                else if (spine3Bone == null && name == "HumanSpine3") spine3Bone = node;
                else if (name == "HumanLCollarbone" || (leftShoulderBone == null && name == "HumanLUpperarm")) leftShoulderBone = node;
                else if (name == "HumanRCollarbone" || (rightShoulderBone == null && name == "HumanRUpperarm")) rightShoulderBone = node;
            }

            int childCount = node.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = node.GetChild(i);
                if (child != null)
                {
                    CollectRecursive(
                        child,
                        coreList,
                        limbList,
                        anchorList,
                        seen,
                        ref headBone,
                        ref pelvisBone,
                        ref spine3Bone,
                        ref leftShoulderBone,
                        ref rightShoulderBone);
                }
            }
        }

        private static void AddIfMissing(Transform t, List<Transform> list, HashSet<Transform> seen)
        {
            if (t != null && seen.Add(t))
                list.Add(t);
        }

        private static void AddUnique(Transform t, List<Transform> list)
        {
            if (t != null && !list.Contains(t))
                list.Add(t);
        }
    }
}
