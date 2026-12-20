using EpochOfWar.Core;
using NUnit.Framework;
using UnityEngine;

namespace EpochOfWar.Tests.EditMode
{
    public sealed class BridgeAudioTests
    {
        [TestCase(CombatSound.WoodBridgeDrop, "sfx_wood_bridge_drop")]
        [TestCase(CombatSound.IronBridgeWinch, "sfx_iron_bridge_winch")]
        [TestCase(CombatSound.IronBridgeDrop, "sfx_iron_bridge_drop")]
        public void EraBridgeCueUsesAnImportedRecording(CombatSound sound, string resourceName)
        {
            AudioClip clip = ProceduralCombatAudio.GetClip(sound);
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.name, Is.EqualTo(resourceName));
            Assert.That(clip.samples, Is.GreaterThan(0));
        }
    }
}
