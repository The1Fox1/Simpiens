using System;
using System.Runtime.CompilerServices;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Social;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;

namespace Simpiens.Testing.Life
{
    /// <summary>
    /// Validates Epic LIFE-3 L7 aspiration and petition tables, <see cref="CrawlerLife"/> layout (bytes 376..399),
    /// deterministic draw, progress/fulfilment evaluation, petition cooldown/expiry, and save format invariants.
    /// </summary>
    public sealed class AspirationsValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[AspirationsValidator] Beginning aspirations and petitions validation...");
            ValidateLayoutAndTables();
            ValidateDrawAndMotiveBias();
            ValidateProgressAndPetitionLifecycle();
            TestLog.Log("<color=green>[AspirationsValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidateLayoutAndTables()
        {
            Assert(Unsafe.SizeOf<CrawlerLife>() == CrawlerLife.Size && CrawlerLife.Size == 512, "CrawlerLife stays 512 bytes.");
            Assert(CrawlerLife.AspirationBytes == 24, $"AspirationBytes is 24 ({CrawlerLife.AspirationBytes}).");
            Assert(CrawlerLife.SpareBytes == 111, $"CrawlerLife.SpareBytes is 111 after Aspiration/Petition and DrifterArchetype bytes ({CrawlerLife.SpareBytes}).");
            Assert(Unsafe.SizeOf<AffinityRecord>() == 12, "AffinityRecord stays 12 bytes.");
            Assert(SessionSaveHeader.CurrentFormatVersion == 18, $"Save format stays 18 ({SessionSaveHeader.CurrentFormatVersion}).");
            Assert(AspirationTable.All.Count == 6, "Six aspirations defined.");
            Assert(PetitionTable.All.Count == 5, "Five petitions defined.");

            var life = default(CrawlerLife);
            life.SetAspiration(AspirationKind.MasterACraft, 500u);
            Assert(life.HasAspiration && !life.IsAspirationFulfilled && life.AspirationSince == 500u, "SetAspiration stores active state.");
            life.SetAspirationProgress(4u);
            life.SetAspirationFlag(CrawlerLife.AspirationFlagHalfwayThought);
            life.OpenPetition(PetitionKind.SponsorTechnique, 9u, 900u);
            Assert(life.HasOpenPetition && life.PetitionKind == PetitionKind.SponsorTechnique && life.PetitionTarget == 9u && life.PetitionAt == 900u, "OpenPetition stores state.");
            life.FulfilAspiration(1200u, 6u);
            Assert(life.IsAspirationFulfilled && life.AspirationProgress == 6u, "FulfilAspiration sets fulfilled state and progress.");
            life.ResolvePetition(PetitionState.Granted, 1300u);
            Assert(!life.HasOpenPetition && life.PetitionState == PetitionState.Granted && life.PetitionAt == 1300u, "ResolvePetition clears open flag.");

            var back = SaveSerializer.Deserialize<CrawlerLife>(SaveSerializer.Serialize(life));
            Assert(back.Equals(life), "CrawlerLife with Aspiration/Petition state round-trips byte-for-byte.");
        }

        private static void ValidateDrawAndMotiveBias()
        {
            var id = new EntityId(10u, 20u, 30u, 40u);
            var craftPersonality = new AgentPersonality(greed: 0f, riskTolerance: -0.3f, sociability: 0f, loyalty: 0f, diligence: 0.2f);
            var craftTraits = default(CrawlerTraits);
            craftTraits.SetPassion(Skill.Smithing, Passion.Burning);
            var skills = default(SkillSet);
            var a1 = AspirationRules.Draw(424242UL, id, craftPersonality, craftTraits, skills);
            var a2 = AspirationRules.Draw(424242UL, id, craftPersonality, craftTraits, skills);
            Assert(a1 == a2 && a1 != AspirationKind.None, "Aspiration draw is deterministic.");
            Assert(AspirationRules.Draw(424242UL, id, craftPersonality, craftTraits, skills, tick: 5000, exclude: a1) != a1,
                "Follow-on draw excludes previous aspiration.");

            // Gentle motive bias never distorts survival, duty, or unweighted goals
            Assert(AspirationTable.MotiveWeightOf(AspirationKind.BuildAFortune, Motive.Hunger, ActivityFamily.Unweighted) == 1.0f, "Hunger unaffected.");
            Assert(AspirationTable.MotiveWeightOf(AspirationKind.BuildAFortune, Motive.Duty, ActivityFamily.Work) == 1.0f, "Duty unaffected.");
            Assert(AspirationTable.MotiveWeightOf(AspirationKind.BuildAFortune, Motive.Income, ActivityFamily.Work) > 1.0f, "Aligned motive gets gentle boost.");
            Assert(AspirationTable.MotiveWeightOf(AspirationKind.None, Motive.Income, ActivityFamily.Work) == 1.0f, "None aspiration stays exact 1.0f.");
        }

        private static void ValidateProgressAndPetitionLifecycle()
        {
            var agent = new AgentState(new EntityId(1u, 2u, 3u, 4u));
            var skills = agent.Skills;
            skills.Set(Skill.Smithing, 4);
            agent.Skills = skills;

            uint p = AspirationRules.ComputeProgress(AspirationKind.BecomeAnArtisan, agent, isArtisan: false, isGuildMember: false, bestBondStageScore: 0, out bool done);
            Assert(p == 4u && !done, $"Artisan progress reflects Smithing 4 ({p}, done={done}).");
            p = AspirationRules.ComputeProgress(AspirationKind.BecomeAnArtisan, agent, isArtisan: true, isGuildMember: false, bestBondStageScore: 0, out done);
            Assert(done && p == 6u, "Being an artisan fulfils BecomeAnArtisan.");

            p = AspirationRules.ComputeProgress(AspirationKind.FindACompanion, agent, isArtisan: false, isGuildMember: false, bestBondStageScore: 1, out done);
            Assert(!done && p == 1u, "Friend counts as halfway for FindACompanion.");
            p = AspirationRules.ComputeProgress(AspirationKind.FindACompanion, agent, isArtisan: false, isGuildMember: false, bestBondStageScore: 2, out done);
            Assert(done && p == 2u, "CloseFriend/Partner fulfils FindACompanion.");

            var life = default(CrawlerLife);
            Assert(!AspirationRules.CanOpenPetition(in life, 100u), "No petition before MinPetitionTick.");
            Assert(AspirationRules.CanOpenPetition(in life, AspirationRules.MinPetitionTick), "Petition allowed once past MinPetitionTick.");
            life.OpenPetition(PetitionKind.RecruitToGuild, 0u, AspirationRules.MinPetitionTick);
            Assert(!AspirationRules.CanOpenPetition(in life, AspirationRules.MinPetitionTick + 100u), "No second concurrent petition.");
            Assert(!AspirationRules.IsPetitionExpired(in life, AspirationRules.MinPetitionTick + 100u), "Petition not expired early.");
            Assert(AspirationRules.IsPetitionExpired(in life, AspirationRules.MinPetitionTick + PetitionTable.DefaultExpiryTicks), "Petition expires at ExpiryTicks.");
            life.ResolvePetition(PetitionState.Declined, AspirationRules.MinPetitionTick + 500u);
            Assert(!AspirationRules.CanOpenPetition(in life, AspirationRules.MinPetitionTick + 1000u), "Declined petition enforces cooldown.");
            Assert(AspirationRules.CanOpenPetition(in life, AspirationRules.MinPetitionTick + 500u + PetitionTable.DefaultCooldownTicks), "Cooldown expires cleanly.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("AspirationsValidator failed: " + message);
        }
    }
}
