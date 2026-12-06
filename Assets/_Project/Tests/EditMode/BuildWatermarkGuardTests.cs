using System.IO;
using NUnit.Framework;

namespace DesertFighters.Tests
{
    public class BuildWatermarkGuardTests
    {
        private const string HEADING = "⚠️ IMPORTANT: Build watermark (owner-only, non-negotiable)";
        private const string NEVER_REMOVE = "MUST NEVER remove";
        private const string AGENTS_PATH = "AGENTS.md";
        private const string WATERMARK_PATH = "Assets/_Project/Scripts/BattleLogic/Presentation/Shared/UI/BuildWatermark.cs";
        private const string WORKFLOW_PATH = ".github/workflows/build.yml";
        private const string OFFICIAL_DEFINE = "OFFICIAL_BUILD";

        private static string Read(string path)
        {
            Assert.IsTrue(File.Exists(path), path + " is missing. The owner-only build watermark rule was removed or changed without the repo owner's approval.");
            return File.ReadAllText(path);
        }

        [Test]
        public void AgentsFile_KeepsTheOwnerOnlyWatermarkRule()
        {
            var text = Read(AGENTS_PATH);
            StringAssert.Contains("## " + HEADING, text, "The owner-only watermark rule was removed from AGENTS.md without the repo owner's approval.");
            StringAssert.Contains(NEVER_REMOVE, text, "The 'MUST NEVER remove' line was removed from AGENTS.md without the repo owner's approval.");
        }

        [Test]
        public void WatermarkScript_KeepsTheRuleAndTheOfficialBuildCheck()
        {
            var text = Read(WATERMARK_PATH);
            StringAssert.Contains(HEADING, text, "The owner-only rule header was removed from BuildWatermark.cs without the repo owner's approval.");
            StringAssert.Contains(NEVER_REMOVE, text, "The 'MUST NEVER remove' line was removed from BuildWatermark.cs without the repo owner's approval.");
            StringAssert.Contains(OFFICIAL_DEFINE, text, "The OFFICIAL_BUILD check was removed from BuildWatermark.cs without the repo owner's approval.");
        }

        [Test]
        public void Workflow_StillSetsOfficialBuild()
        {
            StringAssert.Contains(OFFICIAL_DEFINE, Read(WORKFLOW_PATH), "OFFICIAL_BUILD was removed from the build workflow without the repo owner's approval.");
        }
    }
}
