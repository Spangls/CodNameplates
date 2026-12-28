using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace CodNameplates
{
    public sealed class NameplateManager : MonoBehaviour
    {
        private const float LosIntervalIdle = 0.038f;
        private const float LosIntervalActive = 0.022f;

        private readonly Dictionary<Player, BotTracker> _trackers = new();
        private readonly List<Player> _removeBuffer = new();
        private readonly List<DrawEntry> _drawQueue = new();
        private readonly CameraHelper _camera = new();

        private GameWorld _gameWorld;
        private Action<IPlayer> _onPersonAddHandler;
        private Action<IPlayer> _onDeadOrUnspawnHandler;
        private int _baseLosMask = -1;
        private int _staggerCounter;
        private bool _isAiming;

        private struct DrawEntry
        {
            public BotTracker Tracker;
            public Vector2 GuiPos;
            public float Distance;
        }

        public NameplateManager(IntPtr ptr) : base(ptr)
        {
        }

        public void Awake()
        {
            _onPersonAddHandler = OnPersonAdd;
            _onDeadOrUnspawnHandler = OnPlayerDeadOrUnspawn;
            _baseLosMask = LayerMask.GetMask("HighPolyCollider", "Terrain", "Environment") & ~4;
        }

        public void Update()
        {
            if (!IsInRaid(out GameWorld world))
            {
                if (_gameWorld != null || _trackers.Count > 0)
                    SetGameWorld(null);
                return;
            }

            if (world != _gameWorld)
                SetGameWorld(world);

            HandleToggleKey();

            if (!Plugin.Enabled.Value)
            {
                foreach (var tracker in _trackers.Values)
                    tracker.HideImmediately();
                return;
            }

            if (_trackers.Count == 0)
                PopulateExistingPlayers();

            _camera.Refresh();
            Camera coneCam = _camera.GetConeCamera();
            if (coneCam == null || _gameWorld.MainPlayer == null)
                return;

            Player mainPlayer = _gameWorld.MainPlayer;
            bool hidePmcs = Plugin.HidePmcsOnScavRun.Value && mainPlayer.Side == EPlayerSide.Savage;

            bool handsAiming = false;
            var hands = mainPlayer.HandsController;
            if (hands != null)
                handsAiming = hands.IsAiming;
            _isAiming = handsAiming || _camera.OpticActive;

            float outerDeg = _isAiming ? Plugin.AdsOuterConeAngle.Value : Plugin.HipfireOuterConeAngle.Value;
            float innerDeg = Mathf.Min(_isAiming ? Plugin.AdsInnerConeAngle.Value : Plugin.HipfireInnerConeAngle.Value, outerDeg);
            bool outerPureCylinder = outerDeg >= 179.5f;
            bool innerPureCylinder = innerDeg >= 179.5f;
            float lrDeg = Mathf.Clamp(Plugin.LongRangeAdsAngle.Value, 0.1f, 15f);

            DetectionParams detParams = new DetectionParams
            {
                EyePos = coneCam.transform.position,
                CamFwd = coneCam.transform.forward,
                IsAiming = _isAiming,
                PrimaryMaxDist = _isAiming ? Plugin.AdsMaxDistance.Value : Plugin.HipfireMaxDistance.Value,
                OuterPureCylinder = outerPureCylinder,
                OuterTanHalf = outerPureCylinder ? 0f : Mathf.Tan(Mathf.Clamp(outerDeg * 0.5f, 0.5f, 89f) * Mathf.Deg2Rad),
                OuterMaxRadius = Plugin.OuterMaxRadiusMeters.Value,
                InnerPureCylinder = innerPureCylinder,
                InnerTanHalf = innerPureCylinder ? 0f : Mathf.Tan(Mathf.Clamp(innerDeg * 0.5f, 0.25f, 89f) * Mathf.Deg2Rad),
                InnerMaxRadius = Plugin.InnerMaxRadiusMeters.Value,
                LongRangeEnabled = Plugin.LongRangeAdsEnabled.Value,
                LongRangeMaxDist = Plugin.LongRangeAdsMaxDistance.Value,
                LongRangeTanHalf = Mathf.Tan(lrDeg * 0.5f * Mathf.Deg2Rad),
                LongRangeMaxRadius = Plugin.LongRangeDirectRadiusMeters.Value,
                LosMask = GetCurrentLosMask()
            };

            float now = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            _removeBuffer.Clear();
            foreach (var kvp in _trackers)
            {
                Player p = kvp.Key;
                BotTracker tracker = kvp.Value;

                if (!tracker.IsValid())
                {
                    _removeBuffer.Add(p);
                    continue;
                }

                if (hidePmcs && (tracker.Category == BotCategory.Usec || tracker.Category == BotCategory.Bear))
                {
                    tracker.HideImmediately();
                    continue;
                }

                if (now >= tracker.NextLosCheckTime)
                {
                    tracker.EvaluateVisibility(in detParams);
                    bool active = tracker.IsRevealed || tracker.HitInnerCone || tracker.HitOuterCore || tracker.HitLongRangeAds;
                    tracker.NextLosCheckTime = now + (active ? LosIntervalActive : LosIntervalIdle);
                }

                tracker.TickState(dt, now);
            }

            for (int i = 0; i < _removeBuffer.Count; i++)
                RemovePlayer(_removeBuffer[i]);
        }

        public void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
                return;

            if (!Plugin.Enabled.Value || _gameWorld == null || _camera.MainCamera == null)
                return;

            NameplateRenderer.DrawDebugCones(_camera, _isAiming);

            if (_trackers.Count == 0)
                return;

            _drawQueue.Clear();
            foreach (var tracker in _trackers.Values)
            {
                if (!tracker.IsRevealed || tracker.Alpha <= 0.01f)
                    continue;

                if (!_camera.WorldToGuiPoint(tracker.LastAnchorWorldPos, out Vector2 guiPos, out _))
                    continue;

                _drawQueue.Add(new DrawEntry
                {
                    Tracker = tracker,
                    GuiPos = guiPos,
                    Distance = tracker.LastDistance
                });
            }

            if (_drawQueue.Count == 0)
                return;

            // Draw farthest nameplates first so closer targets render on top
            _drawQueue.Sort((a, b) => b.Distance.CompareTo(a.Distance));

            float scale = Plugin.ScaleWithResolution.Value ? Mathf.Max(0.6f, Screen.height / 1080f) : 1f;
            bool showDist = Plugin.ShowDistance.Value;
            bool upper = Plugin.UppercaseNames.Value;

            for (int i = 0; i < _drawQueue.Count; i++)
            {
                DrawEntry entry = _drawQueue[i];
                BotTracker t = entry.Tracker;
                string label = upper ? t.DisplayName.ToUpperInvariant() : t.DisplayName;
                if (showDist)
                    label = $"{label}  {Mathf.RoundToInt(entry.Distance)}m";

                Color color = BotClassifier.GetColor(t.Category);
                NameplateRenderer.DrawNameplate(entry.GuiPos, label, color, t.Alpha, scale);
            }
        }

        public void OnDestroy()
        {
            SetGameWorld(null);
            _onPersonAddHandler = null;
            _onDeadOrUnspawnHandler = null;
        }

        private void HandleToggleKey()
        {
            KeyCode key = Plugin.ToggleKey.Value;
            if (key != KeyCode.None && Input.GetKeyDown(key))
                Plugin.Enabled.Value = !Plugin.Enabled.Value;
        }

        private int GetCurrentLosMask()
        {
            int mask = _baseLosMask;
            if (mask == -1)
            {
                mask = LayerMask.GetMask("HighPolyCollider", "Terrain", "Environment") & ~4;
                _baseLosMask = mask;
            }

            if (Plugin.FoliageBlocksSight.Value)
                mask |= LayersMaskController.Foliage.value;

            return mask;
        }

        private static bool IsInRaid(out GameWorld world)
        {
            world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
            if (world == null || world.MainPlayer == null)
                return false;

            AbstractGame game = Singleton<AbstractGame>.Instance;
            if (game != null && game.InRaid)
                return true;

            IBotGame botGame = Singleton<IBotGame>.Instance;
            return botGame != null
                && botGame.Status != GameStatus.Stopped
                && botGame.Status != GameStatus.Stopping
                && botGame.Status != GameStatus.SoftStopping;
        }

        private void SetGameWorld(GameWorld world)
        {
            if (_gameWorld != null)
            {
                if (_onPersonAddHandler != null)
                    _gameWorld.OnPersonAdd -= _onPersonAddHandler;

                foreach (var player in _trackers.Keys)
                {
                    if (player != null && _onDeadOrUnspawnHandler != null)
                        player.OnIPlayerDeadOrUnspawn -= _onDeadOrUnspawnHandler;
                }

                _trackers.Clear();
            }

            _gameWorld = world;
            if (_gameWorld != null)
            {
                if (_onPersonAddHandler != null)
                    _gameWorld.OnPersonAdd += _onPersonAddHandler;

                PopulateExistingPlayers();
            }
        }

        private void PopulateExistingPlayers()
        {
            if (_gameWorld == null)
                return;

            var players = _gameWorld.AllAlivePlayersList;
            if (players == null)
                return;

            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p != null && !p.IsYourPlayer)
                    AddPlayer(p);
            }
        }

        private void OnPersonAdd(IPlayer iPlayer)
        {
            if (iPlayer is Player player && !player.IsYourPlayer)
                AddPlayer(player);
        }

        private void OnPlayerDeadOrUnspawn(IPlayer iPlayer)
        {
            if (iPlayer is Player player)
                RemovePlayer(player);
        }

        private void AddPlayer(Player player)
        {
            if (player == null || _trackers.ContainsKey(player) || BotClassifier.IsHeadlessClient(player))
                return;

            if (_onDeadOrUnspawnHandler != null)
                player.OnIPlayerDeadOrUnspawn += _onDeadOrUnspawnHandler;

            float stagger = (_staggerCounter++ % 8) * 0.004f;
            _trackers[player] = new BotTracker(player, _gameWorld?.MainPlayer, stagger);
        }

        private void RemovePlayer(Player player)
        {
            if (player == null)
                return;

            if (_trackers.Remove(player) && _onDeadOrUnspawnHandler != null)
                player.OnIPlayerDeadOrUnspawn -= _onDeadOrUnspawnHandler;
        }
    }
}
