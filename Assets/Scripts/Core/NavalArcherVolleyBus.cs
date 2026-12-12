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

        public NavalVolleyRequest(Vector2 origin, bool facingRight, Vector2 targetGroundPos, int arrowsPerShip)
        {
            Origin = origin;
            FacingRight = facingRight;
            TargetGroundPos = targetGroundPos;
            ArrowsPerShip = arrowsPerShip;
        }
    }

    public static class NavalArcherVolleyBus
    {
        public static event Action<NavalVolleyRequest> OnVolleyRequested;
        public static int TotalVolleysRequested { get; private set; }

        public static void RequestVolley(Vector2 origin, bool facingRight, Vector2 targetGroundPos, int arrowsPerShip = 5)
        {
            TotalVolleysRequested++;
            OnVolleyRequested?.Invoke(new NavalVolleyRequest(origin, facingRight, targetGroundPos, arrowsPerShip));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            OnVolleyRequested = null;
            TotalVolleysRequested = 0;
        }
    }
}
