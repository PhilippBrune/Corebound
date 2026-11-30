using Heartforge.SaveSystem;
using NUnit.Framework;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-18 (Q8): a profile name is drawn in rich-text labels, so tags must not
    // survive, and it is capped at ProfileSelection.MaxNameLength.
    public sealed class ProfileNameTests
    {
        [Test]
        public void NamesAreTrimmedStrippedOfTagsAndCut()
        {
            Assert.AreEqual(string.Empty, ProfileSelection.SanitizeName(null));
            Assert.AreEqual(string.Empty, ProfileSelection.SanitizeName("   "));
            Assert.AreEqual("Anna", ProfileSelection.SanitizeName("  Anna\n"));
            Assert.AreEqual("bcolor=redX", ProfileSelection.SanitizeName("<b><color=red>X"));
            Assert.AreEqual(ProfileSelection.MaxNameLength, ProfileSelection.SanitizeName(new string('x', 40)).Length);
        }
    }
}
