#nullable disable

using System;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    [Serializable]
    public sealed class AcreV2RulesData
    {
        public string stageId = "Era2_BurningKeep";
        public float seaSurfaceY = -1.35f;
        public float sinkWorldY = -2.35f;
        public float killZoneY = -3.20f;
        public float heatPlumeApexBonus = 1.80f;
        public float charredPlankWarningSec = 0.60f;
        public float charredPlankRespawnSec = 6.00f;
        public float drawbridgeLowerSec = 0.40f;
        public float bucketSeverDelaySec = 0.10f;
        public float seaFireWallDurationSec = 8.00f;
        public float boatRetreatDurationSec = 3.20f;
        public float cageSwingPeriodSec = 2.20f;
        public float assassinWarnSec = 0.60f;
        public float assassinRecoverSec = 1.20f;
        public float barrelPushSpeed = 2.20f;
        public float barrelRollSpeed = 4.20f;
        public float barrelBlastRadius = 2.85f;
        public int barrelEnemyBlastDamage = 38;
        public float siphonPaintSec = 0.80f;
        public float siphonSpraySec = 1.00f;
        public float siphonVentSec = 2.50f;
        public float siphonTankBlastRadius = 3.00f;
        public float wardenStunSec = 3.00f;
        public float wardenFinalCutHpRatio = 0.40f;
        public float wardenBrazierBurnSec = 2.50f;
        public float trialWarning;
        public int previewBarrelBlast;
        public int previewSpray;
        public int heroDamageLock = 1; // Legacy development metadata only.

        private static AcreV2RulesData cached;

        public static AcreV2RulesData Load()
        {
            if (cached != null)
                return cached;
            TextAsset asset = Resources.Load<TextAsset>("Data/burning_keep_v2");
            if (asset && !string.IsNullOrWhiteSpace(asset.text))
            {
                cached = JsonUtility.FromJson<AcreV2RulesData>(asset.text);
                if (cached != null)
                    return cached;
            }
            cached = new AcreV2RulesData();
            return cached;
        }
    }
}
