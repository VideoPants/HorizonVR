using HorizonVR.Speech;
using NUnit.Framework;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>The always-on microphone stays closed during PlayMode tests (no real speech turns, no noise).</summary>
    [SetUpFixture]
    public sealed class VoiceOffForTests
    {
        [OneTimeSetUp] public void MicOff() => VoiceCapture.DisabledForTests = true;
        [OneTimeTearDown] public void MicBack() => VoiceCapture.DisabledForTests = false;
    }
}
