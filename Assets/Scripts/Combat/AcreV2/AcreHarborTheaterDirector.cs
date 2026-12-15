#nullable disable

using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    public enum AcreHarborTheaterState
    {
        DockSkirmish,
        Ascent,
        SeaFireWall,
        BurningHarbor,
        KeepBreach
    }

    /// <summary>
    /// Living Harbor Theater for 1191 Acre V2 (ZERO 6-ship template, ZERO catapults):
    /// manages the 2 distant landing boats + sea-fire wall triggered by AcreSeaFireBucketChain + horizon parallax sink.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AcreHarborTheaterDirector : MonoBehaviour
    {
        [SerializeField] private Transform[] landingBoats = new Transform[0];
        [SerializeField] private GameObject[] seaFireWallSegments = new GameObject[0];
        [SerializeField] private float seaFireDurationSec = 8.0f;
        [SerializeField] private float boatRetreatDurationSec = 3.2f;

        private AcreHarborTheaterState state = AcreHarborTheaterState.DockSkirmish;
        private float stateTimer;
        private float retreatElapsed;
        private Vector3[] boatStartPos;
        private bool boatsRetreating;
        private bool subscribed;
        private Transform heroTransform;

        public AcreHarborTheaterState CurrentState => state;
        public int LandingBoatCount => landingBoats != null ? landingBoats.Length : 0;
        public int ActiveSeaFireSegments { get; private set; }
        public bool BoatsRetreating => boatsRetreating;

        public void Configure(Transform[] boats, GameObject[] fireSegments, float fireDur = 8.0f, float retreatDur = 3.2f)
        {
            landingBoats = boats ?? new Transform[0];
            seaFireWallSegments = fireSegments ?? new GameObject[0];
            seaFireDurationSec = fireDur;
            boatRetreatDurationSec = retreatDur;
            CacheStarts();
            SetFireSegments(0);
            EnsureSubscribed();
        }

        private void Awake() => CacheStarts();
        private void OnEnable() => EnsureSubscribed();
        private void OnDisable() => Unsubscribe();
        private void OnDestroy() => Unsubscribe();

        private void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            EncounterSignalBus.OnSignalPublished += OnSignal;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            EncounterSignalBus.OnSignalPublished -= OnSignal;
        }

        private void CacheStarts()
        {
            if (landingBoats == null) return;
            boatStartPos = new Vector3[landingBoats.Length];
            for (int i = 0; i < landingBoats.Length; i++)
                boatStartPos[i] = landingBoats[i] ? landingBoats[i].localPosition : Vector3.zero;
        }

        private void OnSignal(EncounterSignal signal)
        {
            if (signal.Kind == "acre.bucket_impact")
            {
                state = AcreHarborTheaterState.SeaFireWall;
                stateTimer = seaFireDurationSec;
                boatsRetreating = true;
                retreatElapsed = 0f;
                SetFireSegments(seaFireWallSegments != null ? seaFireWallSegments.Length : 6);
                EncounterSignalBus.Publish(new EncounterSignal("acre.seafire_started", signal.Position, 12f, gameObject));
            }
            else if (signal.Kind == "acre.warden_executed")
            {
                state = AcreHarborTheaterState.KeepBreach;
            }
        }

        private void Update()
        {
            if (!heroTransform && Application.isPlaying)
            {
                var hero = FindAnyObjectByType<HeroMovementController>();
                if (hero) heroTransform = hero.transform;
            }
            float heroY = heroTransform ? heroTransform.position.y : 0f;
            StepTheater(Time.deltaTime, heroY);
        }

        public void StepTheater(float dt, float heroY = 0f)
        {
            if (dt <= 0f) return;

            if (state == AcreHarborTheaterState.DockSkirmish && heroY > 1.0f)
                state = AcreHarborTheaterState.Ascent;

            if (state == AcreHarborTheaterState.SeaFireWall)
            {
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    state = AcreHarborTheaterState.BurningHarbor;
                    SetFireSegments(Mathf.Min(4, seaFireWallSegments != null ? seaFireWallSegments.Length : 4));
                }
            }

            if (boatsRetreating && landingBoats != null && boatStartPos != null)
            {
                retreatElapsed = Mathf.Min(boatRetreatDurationSec, retreatElapsed + dt);
                float t = Mathf.Clamp01(retreatElapsed / Mathf.Max(0.1f, boatRetreatDurationSec));
                for (int i = 0; i < landingBoats.Length; i++)
                {
                    if (!landingBoats[i]) continue;
                    float shift = (i % 2 == 0 ? -14f : 14f) * t;
                    landingBoats[i].localPosition = boatStartPos[i] + new Vector3(shift, 0f, 0f);
                }
            }
        }

        public static float ComputeHorizonScreenY(float cameraY) => -1.85f - 0.34f * (cameraY - 3.35f);

        private void SetFireSegments(int count)
        {
            ActiveSeaFireSegments = count;
            if (seaFireWallSegments == null) return;
            for (int i = 0; i < seaFireWallSegments.Length; i++)
            {
                if (seaFireWallSegments[i])
                    seaFireWallSegments[i].SetActive(i < count);
            }
        }
    }
}
