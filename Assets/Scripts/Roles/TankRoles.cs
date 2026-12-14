using System;
using System.Collections.Generic;
using FishBreeder.Core;
using FishBreeder.Store;
using UnityEngine;

namespace FishBreeder.Core
{
    /// <summary>
    /// Tank types (redesign module 2). Each type keeps its water its own way:
    /// Breeder: bare bottom, few surfaces for bacteria, so it never holds much of a colony; lots of
    /// water changes instead. Display: deep gravel, rocks and roots hold a big colony that hardly
    /// starves; left alone and stable it earns a Mature badge, and Self-sustaining once it goes a
    /// week without a water change. For sale: an ordinary colony that survives selling out, and an
    /// extra water change for the restock spikes.
    /// </summary>
    [Serializable]
    public class TankRolesBalance
    {
        [Tooltip("Off: every tank type keeps its water the same way, and display tanks earn no badges.")]
        public bool enabled = true;
        [Tooltip("Per tank type: room for bacteria on its surfaces (x the Nitrogen section's surface room), extra water changes per session, and how fast an unused colony starves (x).")]
        public List<TankRoleWaterBalance> roles = TankRoleWaterBalance.CreateDefaults();

        [Header("Display tank badges")]
        [Tooltip("Days in a row (two time steps each) a display tank must stay cycled with ammonia and nitrite under the limits below and nitrate under its limit to become Mature. A bad time step halves the count.")]
        public float matureDays = 14f;
        public float stableAmmonia = 0.25f, stableNitrite = 0.25f, stableNitrate = 40f;
        [Tooltip("A Mature display tank that goes this many days without a water change is Self-sustaining: its plants keep the nitrate down.")]
        public float selfSustainingDays = 7f;
        [Tooltip("Foot traffic from each Mature display tank, and from each Self-sustaining one instead (0.1 = +10%).")]
        public float matureTraffic = 0.08f, selfSustainingTraffic = 0.18f;
        [Tooltip("Shopkeeping XP the first time a tank earns each badge in a row.")]
        public int xpMature = 40, xpSelfSustaining = 60;

        public TankRoleWaterBalance For(TankRole role)
        {
            if (roles != null) foreach (var r in roles) if (r != null && r.role == role) return r;
            return null;
        }
    }

    [Serializable]
    public class TankRoleWaterBalance
    {
        public TankRole role;
        public float surfaceRoom = 1f;
        public int extraWaterChanges;
        public float starving = 1f;

        static TankRoleWaterBalance Make(TankRole role, float room, int changes, float starving) => new TankRoleWaterBalance { role = role, surfaceRoom = room, extraWaterChanges = changes, starving = starving };

        public static List<TankRoleWaterBalance> CreateDefaults() => new List<TankRoleWaterBalance>
        {
            Make(TankRole.Breeder, 0.4f, 2, 1f),
            Make(TankRole.Display, 1.6f, 0, 0.4f),
            Make(TankRole.ForSale, 1f, 1, 0.5f),
            Make(TankRole.Quarantine, 0.4f, 1, 1f),
            Make(TankRole.Exhibit, 1.6f, 0, 0.4f),
            Make(TankRole.Holding, 1f, 1, 0.5f),
        };
    }

    public partial class BalanceData
    {
        public TankRolesBalance tankRoles = new TankRolesBalance();
    }

    [Serializable]
    public class RolesSave
    {
        public bool saved;
        public float stableSteps;
        public bool mature, selfSustaining;
    }

    public partial class TankSave
    {
        /// <summary>A display tank's badge progress (Roles/).</summary>
        public RolesSave roles;
    }
}

namespace FishBreeder
{
    public partial class Tank
    {
        /// <summary>Good time steps in a row (halved by a bad one).</summary>
        float stableSteps;
        bool mature, selfSustaining;

        static TankRolesBalance RolesRules => Balance.Data.tankRoles;
        static bool RolesOn => RolesRules != null && RolesRules.enabled && NitrogenOn;
        TankRoleWaterBalance RoleWater => RolesOn ? RolesRules.For(Role) : null;

        /// <summary>A display tank that has stayed cycled and clean for long enough.</summary>
        public bool IsMature => RolesOn && Role == Store.TankRole.Display && mature;
        /// <summary>A Mature display tank that has gone a week without a water change.</summary>
        public bool IsSelfSustaining => IsMature && selfSustaining;
        /// <summary>Days of the run towards Mature, and the days it needs.</summary>
        public float StableDays => stableSteps * 0.5f;

        partial void RolesSurfaceRoom(ref float room)
        {
            var r = RoleWater;
            if (r != null) room *= Mathf.Max(0f, r.surfaceRoom);
        }

        partial void RolesWaterChanges(ref int changes)
        {
            var r = RoleWater;
            if (r != null) changes += r.extraWaterChanges;
        }

        partial void RolesStarving(ref float starving)
        {
            var r = RoleWater;
            if (r != null) starving *= Mathf.Max(0f, r.starving);
        }

        /// <summary>Time step: a display tank's run of stable water, and its badges.</summary>
        partial void RolesTimeStep()
        {
            if (!RolesOn || Role != Store.TankRole.Display) return;
            var r = RolesRules;
            bool hasFish = residents.Count > 0;
            bool stable = hasFish && Cycle == CycleState.Cycled && ammonia <= r.stableAmmonia && nitrite <= r.stableNitrite && nitrate <= r.stableNitrate;
            stableSteps = stable ? stableSteps + 1f : Mathf.Floor(stableSteps * 0.5f);
            bool wasMature = mature, wasSelf = selfSustaining;
            mature = stableSteps >= r.matureDays * 2f;
            selfSustaining = mature && StepsSinceWaterChange >= r.selfSustainingDays * 2f;
            if (mature && !wasMature)
            {
                Progression.Award(XpTrack.Shopkeeping, r.xpMature);
                GameLog.Add($"{Title} is a Mature display tank: its water has been steady for {r.matureDays:0} days. It brings in more customers.");
            }
            else if (!mature && wasMature) GameLog.Add($"{Title} lost its Mature badge: the water went off. Keep it cycled and clean to earn it back.");
            if (selfSustaining && !wasSelf)
            {
                Progression.Award(XpTrack.Shopkeeping, r.xpSelfSustaining);
                GameLog.Add($"{Title} is Self-sustaining: {r.selfSustainingDays:0} days with no water change and the water's still clean.");
            }
        }

        partial void SaveRoles(TankSave s) => s.roles = new RolesSave { saved = true, stableSteps = stableSteps, mature = mature, selfSustaining = selfSustaining };

        partial void LoadRoles(TankSave s)
        {
            if (s.roles == null || !s.roles.saved) return;
            stableSteps = Mathf.Max(0f, s.roles.stableSteps);
            mature = s.roles.mature;
            selfSustaining = s.roles.selfSustaining;
        }
    }
}

namespace FishBreeder.Shop
{
    public partial class ShopDay
    {
        /// <summary>Mature and Self-sustaining display tanks bring in more customers.</summary>
        partial void RolesTraffic(ref Traffic traffic)
        {
            var r = Balance.Data.tankRoles;
            if (r == null || !r.enabled || layout == null) return;
            foreach (var storeTank in layout.Tanks)
            {
                if (storeTank == null || storeTank.Role != TankRole.Display) continue;
                if (storeTank.Tank.IsSelfSustaining) traffic.display += r.selfSustainingTraffic;
                else if (storeTank.Tank.IsMature) traffic.display += r.matureTraffic;
            }
        }
    }
}

namespace FishBreeder.Core
{
    public partial class FishTankHUD
    {
        /// <summary>A display tank's badges, or how far it is from Mature.</summary>
        partial void DrawRoleBadges()
        {
            var r = Balance.Data.tankRoles;
            if (r == null || !r.enabled || storeTank == null || storeTank.Role != TankRole.Display) return;
            if (tank.IsSelfSustaining) ui.Label($"<color={UiTheme.LeafHex}><b>Self-sustaining</b></color> display: its plants keep the water clean. Customers love it.", "fb-small");
            else if (tank.IsMature) ui.Label($"<color={UiTheme.LeafHex}><b>Mature</b></color> display. {r.selfSustainingDays:0} days with no water change makes it Self-sustaining ({tank.StepsSinceWaterChange / 2} so far).", "fb-small");
            else ui.Label($"Display: {tank.StableDays:0} of {r.matureDays:0} steady days to Mature (cycled, clean tests).", "fb-small");
        }
    }
}
