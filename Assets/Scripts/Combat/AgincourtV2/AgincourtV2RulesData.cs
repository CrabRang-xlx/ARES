#nullable disable

using System;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    [Serializable]
    public sealed class AgincourtV2RulesData
    {
        public string stageId = "Era2_Boss_Agincourt";
        public float trenchFloorY = -2.80f;
        public float waterLineY = -2.90f;
        public float killZoneY = -4.20f;
        public float mudSpeedMultiplier = 0.55f;
        public float windCycleSec = 7.00f;
        public float windGustSec = 4.00f;
        public float windLullSec = 3.00f;
        public float windAirBiasFraction = 0.20f;
        public float windHeadArrowSpeedMul = 0.80f;
        public float leeZoneMinX = 124.0f;
        public float leeZoneMaxX = 159.0f;
        public float stakeGateFallSec = 0.65f;
        public int stakeGateVolleyHits = 2;
        public float stormCycleSec = 6.00f;
        public float stormFlashStartSec = 5.55f;
        public float stormFlashEndSec = 5.77f;
        public float puddleConductRadius = 5.00f;
        public int puddleEnemyLightningDamage = 40;
        public float mudHoundSpeed = 6.40f;
        public float mudHoundTelegraphSec = 0.42f;
        public float mudHoundMiredSec = 1.50f;
        public float stakeAmbusherTelegraphSec = 0.40f;
        public float stakeAmbusherRearmSec = 2.00f;
        public float signalBearerPlantSec = 1.20f;
        public float signalBearerPoleFallSec = 0.55f;
        public float canopyScoutWarnSec = 0.65f;
        public float canopyScoutMiredSec = 1.80f;
        public float canopyScoutRecoverSec = 0.90f;
        public float rainCommanderHornPeriodSec = 8.00f;
        public float rainCommanderHornDurationSec = 1.40f;
        public float rainCommanderStaggerSec = 2.50f;
        public float s6GateX = 230.40f;
        public float bossTriggerX = 232.00f;
        public float bossArenaMinX = 236.00f;
        public float trialMud, trialSpacing;
        public int previewLightning;
        public int previewCommanderHeavy;
        public int heroDamageLock = 1; // Legacy development metadata only.

        private static AgincourtV2RulesData cached;

        public static AgincourtV2RulesData Load()
        {
            if (cached != null)
                return cached;
            TextAsset asset = Resources.Load<TextAsset>("Data/agincourt_v2_rules");
            if (asset && !string.IsNullOrWhiteSpace(asset.text))
            {
                cached = JsonUtility.FromJson<AgincourtV2RulesData>(asset.text);
                if (cached != null)
                    return cached;
            }
            cached = new AgincourtV2RulesData();
            return cached;
        }
    }
}
