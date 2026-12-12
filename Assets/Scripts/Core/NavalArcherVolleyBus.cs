using System;
using UnityEngine;

namespace EpochOfWar.Core
{
    public readonly struct NavalVolleyRequest
    {
        public readonly Vector2 Origin;
        public readonly bool FacingRight;
        public readonly Vector2 TargetGroundPos;
        public readonly int ArrowsPerShip;
        public readonly GameObject Source;
        public readonly string RangedWeaponId;

        public NavalVolleyRequest(Vector2 origin, bool facingRight, Vector2 targetGroundPos, int arrowsPerShip)
            : this(origin, facingRight, targetGroundPos, arrowsPerShip, null, null)
        {
        }

        public NavalVolleyRequest(Vector2 origin, bool facingRight, Vector2 targetGroundPos, int arrowsPerShip,
            GameObject source, string rangedWeaponId)
        {
            Origin = origin;
            FacingRight = facingRight;
            TargetGroundPos = targetGroundPos;
            ArrowsPerShip = arrowsPerShip;
            Source = source;
            RangedWeaponId = rangedWeaponId;
        }
    }

    public static class NavalArcherVolleyBus
    {
        public static event Action<NavalVolleyRequest> OnVolleyRequested;
        public static int TotalVolleysRequested { get; private set; }

        public static void RequestVolley(Vector2 origin, bool facingRight, Vector2 targetGroundPos, int arrowsPerShip = 5)
        {
            RequestVolley(origin, facingRight, targetGroundPos, null, null, arrowsPerShip);
        }

        public static void RequestVolley(Vector2 origin, bool facingRight, Vector2 targetGroundPos, GameObject source,
            string rangedWeaponId, int arrowsPerShip = 5)
        {
            TotalVolleysRequested++;
            OnVolleyRequested?.Invoke(new NavalVolleyRequest(origin, facingRight, targetGroundPos, arrowsPerShip,
                source, rangedWeaponId));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            OnVolleyRequested = null;
            TotalVolleysRequested = 0;
        }
    }
}
