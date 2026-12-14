#nullable disable

using System;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Player
{
    [Serializable]
    public sealed class WeaponAnimationSet
    {
        public string motionFamily;
        public Sprite[] idleFrames;
        public Sprite[] runFrames;
        public Sprite[] jumpFrames;
        public Sprite[] dashAttackFrames;
        public Sprite[] jumpAttackFrames;
        public Sprite[] comboFrames;
        public Sprite[] rangedShotFrames;
        public Sprite[] bowWalkAimFrames;
        public Sprite[] hurtFrames;
        public Sprite[] deathFrames;
        public Sprite[] igniteFrames;
        [Min(0f)] public float movesetFps;
        [Min(0f)] public float comboFps;
    }

    [DisallowMultipleComponent]
    public sealed class HeroWeaponMovesetLibrary : MonoBehaviour
    {
        [SerializeField] private WeaponAnimationSet[] animationSets = Array.Empty<WeaponAnimationSet>();

        public void ApplyForWeapon(WeaponData meleeWeapon, WeaponData rangedWeapon, HeroAnimatorDriver driver)
        {
            if (driver)
                driver.ApplyWeaponAnimationSets(FindSet(meleeWeapon), FindSet(rangedWeapon));
        }

        private WeaponAnimationSet FindSet(WeaponData weapon)
        {
            if (weapon == null || string.IsNullOrEmpty(weapon.motionFamily) || animationSets == null)
                return null;

            foreach (var set in animationSets)
            {
                if (set != null && set.motionFamily == weapon.motionFamily)
                    return set;
            }

            return null;
        }
    }
}
