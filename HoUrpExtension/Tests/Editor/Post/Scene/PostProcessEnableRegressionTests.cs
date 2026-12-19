using NUnit.Framework;
using UnityEngine;
using HoUrpExtension.PostProcessing;

namespace HoUrpExtension.Tests
{
    public sealed class PostProcessEnableRegressionTests
    {
        [TestCase(HoPostEffect.ColorGradingCustom)]
        [TestCase(HoPostEffect.DepthOfField)]
        [TestCase(HoPostEffect.RTDI)]
        public void MasterSwitchControlsEveryStage(HoPostEffect effect)
        {
            var volume = ScriptableObject.CreateInstance<HoPostVolume>();
            try
            {
                volume.layers.value.Add(new HoPostLayer {
                    enabled = true, intensity = 1, effect = effect
                });
                volume.Enable.Override(true);
                Assert.IsTrue(volume.IsActive());
                volume.Enable.Override(false);
                Assert.IsFalse(volume.IsActive(), "Existing active layers must not bypass the master switch.");
                volume.Enable.Override(true);
                Assert.IsTrue(volume.IsActive());
                volume.active = false;
                Assert.IsFalse(volume.IsActive());
            }
            finally { Object.DestroyImmediate(volume); }
        }
    }
}
