using HorizonVR.Platform;
using NUnit.Framework;
using UnityEngine;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>Backend address resolution and the shared keyboard + XR controller actions.</summary>
    public class PlatformSettingsTests
    {
        string _saved;

        [SetUp] public void SetUp() => _saved = PlayerPrefs.GetString(BackendSettings.OverrideKey, "");
        [TearDown] public void TearDown() => BackendSettings.SetOverride(_saved);

        [Test]
        public void SettingsAsset_DesktopIsLocal_HeadsetIsTheLaptop()
        {
            var s = BackendSettings.Current;
            Assert.IsNotNull(s, "Resources/HorizonVR/BackendSettings.asset");
            Assert.AreEqual("http://127.0.0.1:8000", s.desktopUrl);
            StringAssert.StartsWith("http://", s.deviceUrl);
            Assert.AreNotEqual(s.desktopUrl, s.deviceUrl, "a headset cannot reach 127.0.0.1 on the laptop");
            Assert.AreEqual(s.desktopUrl, s.UrlForThisPlatform, "the Editor uses the desktop URL");
        }

        [Test]
        public void Resolve_ExplicitThenSavedThenAsset()
        {
            BackendSettings.SetOverride("");
            Assert.AreEqual(BackendSettings.Current.desktopUrl, BackendSettings.ResolveUrl(null, out var source));
            Assert.AreEqual("BackendSettings asset", source);

            BackendSettings.SetOverride("http://10.0.0.5:8000/");
            Assert.AreEqual("http://10.0.0.5:8000", BackendSettings.ResolveUrl(null, out source), "trailing slash trimmed");
            Assert.AreEqual("saved override", source);

            Assert.AreEqual("http://example:9000", BackendSettings.ResolveUrl("http://example:9000", out source));
            Assert.AreEqual("component override", source);
            Assert.AreEqual("http://10.0.0.5:8000", BackendSettings.ResolveUrl("not a url"), "invalid overrides are skipped");
        }

        [TestCase(HorizonControls.PushToTalk)]
        [TestCase(HorizonControls.Back)]
        public void EveryAction_HasKeyboardAndControllerBindings(string path)
        {
            var action = HorizonControls.Asset.FindAction(path);
            Assert.IsNotNull(action, path);
            bool keyboard = false, xr = false;
            foreach (var b in action.bindings)
            {
                keyboard |= b.path.StartsWith("<Keyboard>");
                xr |= b.path.StartsWith("<XRController>");
            }

            Assert.IsTrue(keyboard && xr, path + " works on the desktop and in the headset");
        }

        [Test]
        public void Hints_ReadLikeTheHardware()
        {
            Assert.AreEqual("V", HorizonControls.Hint(HorizonControls.PushToTalk), "Editor without headset");
            Assert.AreEqual("Esc", HorizonControls.Hint(HorizonControls.Back));
            Assert.AreEqual("B", HorizonControls.QuestName("<XRController>{RightHand}/secondaryButton"));
            Assert.AreEqual("Y", HorizonControls.QuestName("<XRController>{LeftHand}/secondaryButton"));
            Assert.AreEqual("Menu", HorizonControls.QuestName("<XRController>{LeftHand}/menu"));
        }
    }
}
