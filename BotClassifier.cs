using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EFT;
using UnityEngine;

namespace CodNameplates
{
    internal enum BotCategory
    {
        Teammate,
        Boss,
        Guard,
        Raider,
        Usec,
        Bear,
        Scav
    }

    internal static class BotClassifier
    {
        private static readonly Regex HeadlessRegex =
            new(@"^headless_[a-fA-F0-9]{24}$", RegexOptions.Compiled);

        private static readonly HashSet<WildSpawnType> BossRoles = new()
        {
            WildSpawnType.bossTest,
            WildSpawnType.bossBully,
            WildSpawnType.bossKilla,
            WildSpawnType.bossKojaniy,
            WildSpawnType.bossGluhar,
            WildSpawnType.bossSanitar,
            WildSpawnType.bossTagilla,
            WildSpawnType.bossKnight,
            WildSpawnType.followerBigPipe,
            WildSpawnType.followerBirdEye,
            WildSpawnType.bossZryachiy,
            WildSpawnType.bossBoar,
            WildSpawnType.bossBoarSniper,
            WildSpawnType.bossKolontay,
            WildSpawnType.bossPartisan,
            WildSpawnType.sectantPriest,
            WildSpawnType.sectactPriestEvent,
            WildSpawnType.gifter,
            WildSpawnType.infectedTagilla,
            WildSpawnType.bossTagillaAgro,
            WildSpawnType.bossKillaAgro,
            WildSpawnType.bossWedge,
            WildSpawnType.bossBullyBlackDiv,
            WildSpawnType.bossWedgeLab,
            WildSpawnType.bossScourgeEventLab
        };

        private static readonly HashSet<WildSpawnType> GuardRoles = new()
        {
            WildSpawnType.followerTest,
            WildSpawnType.followerBully,
            WildSpawnType.followerKojaniy,
            WildSpawnType.followerGluharAssault,
            WildSpawnType.followerGluharSecurity,
            WildSpawnType.followerGluharScout,
            WildSpawnType.followerGluharSnipe,
            WildSpawnType.followerSanitar,
            WildSpawnType.followerTagilla,
            WildSpawnType.followerZryachiy,
            WildSpawnType.followerBoar,
            WildSpawnType.followerBoarClose1,
            WildSpawnType.followerBoarClose2,
            WildSpawnType.followerKolontayAssault,
            WildSpawnType.followerKolontaySecurity,
            WildSpawnType.tagillaHelperAgro,
            WildSpawnType.sectantWarrior,
            WildSpawnType.sectantPredvestnik,
            WildSpawnType.sectantPrizrak,
            WildSpawnType.sectantOni,
            WildSpawnType.followerBullyBlackDiv,
            WildSpawnType.followerWedgeLab,
            WildSpawnType.followerScourgeEventLab
        };

        private static readonly HashSet<WildSpawnType> RaiderRoles = new()
        {
            WildSpawnType.pmcBot,
            WildSpawnType.exUsec,
            WildSpawnType.exUsecFree,
            WildSpawnType.arenaFighter,
            WildSpawnType.arenaFighterEvent,
            WildSpawnType.blackDivision,
            WildSpawnType.pmcBotBlackDiv,
            WildSpawnType.pmcBotBlackDivSeason,
            WildSpawnType.vsRF,
            WildSpawnType.vsRFSniper,
            WildSpawnType.vsRFFight,
            WildSpawnType.sentry,
            WildSpawnType.shooterBTR
        };

        internal static BotCategory Classify(Player player, Player mainPlayer)
        {
            if (mainPlayer != null)
            {
                string myGroup = mainPlayer.GroupId;
                if (!string.IsNullOrEmpty(myGroup) && player.GroupId == myGroup)
                    return BotCategory.Teammate;
            }

            WildSpawnType role = WildSpawnType.assault;
            bool hasRole = false;
            var profile = player.Profile;
            if (profile != null && profile.Info != null && profile.Info.Settings != null)
            {
                role = profile.Info.Settings.Role;
                hasRole = true;
            }

            if (hasRole)
            {
                string roleName = role.ToString();
                if (BossRoles.Contains(role) || roleName.StartsWith("boss", StringComparison.OrdinalIgnoreCase))
                    return BotCategory.Boss;

                if (GuardRoles.Contains(role) || roleName.StartsWith("follower", StringComparison.OrdinalIgnoreCase))
                    return BotCategory.Guard;

                if (RaiderRoles.Contains(role))
                    return BotCategory.Raider;

                if (role == WildSpawnType.pmcUSEC)
                    return BotCategory.Usec;

                if (role == WildSpawnType.pmcBEAR)
                    return BotCategory.Bear;
            }

            if (player.Side == EPlayerSide.Usec)
                return BotCategory.Usec;

            if (player.Side == EPlayerSide.Bear)
                return BotCategory.Bear;

            return BotCategory.Scav;
        }

        internal static Color GetColor(BotCategory category) => category switch
        {
            BotCategory.Teammate => Plugin.TeammateColor.Value,
            BotCategory.Boss => Plugin.BossColor.Value,
            BotCategory.Guard => Plugin.GuardColor.Value,
            BotCategory.Raider => Plugin.RaiderColor.Value,
            BotCategory.Usec => Plugin.UsecColor.Value,
            BotCategory.Bear => Plugin.BearColor.Value,
            _ => Plugin.ScavColor.Value
        };

        internal static string GetDisplayName(Player player)
        {
            var profile = player?.Profile;
            if (profile == null)
                return "?";

            string name = null;
            try
            {
                name = profile.GetCorrectedNickname();
            }
            catch
            {
                // Fallback below
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                try
                {
                    name = profile.Nickname;
                }
                catch
                {
                    name = null;
                }
            }

            name = name?.Trim();
            return string.IsNullOrEmpty(name) ? "?" : name;
        }

        internal static bool IsHeadlessClient(Player player)
        {
            string nick = GetDisplayName(player);
            return !string.IsNullOrEmpty(nick) && HeadlessRegex.IsMatch(nick);
        }
    }
}
