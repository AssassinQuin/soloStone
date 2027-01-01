using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using System;
using System.IO;
using System.Linq;

// 牌池只能依赖当前已公开的证据。用同一个种子比较版本和逐槽抽样结果。
internal static class AuditHiddenPoolProof
{
    [GroupProof("audit-hidden-pool")]
    internal static void Run()
    {
        MechanicProof.Check(CommandLine.Parse(new[] { "--strict-pool" }).StrictPool
            && CommandLine.Parse(Array.Empty<string>()).StrictPool
            && !CommandLine.Parse(new[] { "--allow-private-pool" }).StrictPool, "public pooling is the default, with explicit legacy opt-out");
        string meta = DeckList.FindFile("data/league/wild-meta-2026-12.json");
        Game Make(string id, int count = 8)
        {
            var mine = ProofScaffold.SmokeDeck("HERO_07", "mine", ("CS2_168", 8));
            var theirs = ProofScaffold.SmokeDeck("HERO_07", "theirs", (id, count));
            return Runner.NewGame(new GameSpec(mine, theirs, 17) { Shuffled = false });
        }
        var a = Make("CS2_168");
        var b = Make("CS2_172");
        var first = Enumerable.Repeat("CS2_168", 8).ToArray();
        var second = Enumerable.Repeat("CS2_172", 8).ToArray();
        static void Unavailable(Func<WorldSample> sample)
        {
            try { sample(); }
            catch (InvalidOperationException e) when (e.Message.Contains("public pool")) { return; }
            throw new InvalidOperationException("strict sampling must reject an empty or insufficient public pool");
        }

        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{\"archetypes\":[]}");
            Archetypes.Load(path);
            WorldSample old = WorldSampler.Sample(a, a.Player2, null, first, 7);
            WorldSample changed = WorldSampler.Sample(a, a.Player2, null, second, 7);
            MechanicProof.Check(old.Redrawn > 0 && changed.Residual == old.Residual + old.Redrawn
                && changed.Redrawn == 0, $"legacy fallback depends on the private list {old.Redrawn}/{old.Residual} {changed.Redrawn}/{changed.Residual}");
            Unavailable(() => WorldSampler.Sample(a, a.Player2, null, first, 7, strictPool: true));
        }
        finally
        {
            Archetypes.Load(meta);
            File.Delete(path);
        }

        var deck = DeckList.AllFromMetaFile(meta).First(d => d.Id == CommandLine.Boarlock);
        var candidates = Archetypes.ForClass(a.Player2.Hero.Card.Class);
        int row = candidates.ToList().FindIndex(c => c.Name == deck.Archetype);
        var belief = new float[Observation.MaxCandidates];
        belief[row] = 1;
        WorldSample Draw(Game g, string[] list, ulong seed = 7) =>
            WorldSampler.Sample(g, g.Player2, belief, list, seed, strictPool: true);
        var ids = candidates[row].CardIds.Where(id => HiddenZoneRules.DefinitionSwappable(Cards.FromId(id))).Take(2).ToArray();
        a = Make(ids[0]);
        b = Make(ids[1]);
        var x = Draw(a, first);
        var y = Draw(b, second);
        var z = Draw(a, second);
        MechanicProof.Check(x.Redrawn > 0 && x.VersionIndex >= 0 && x.ArchetypeIndex == Archetypes.IndexOf(deck.Archetype)
            && new[] { y, z }.All(s => x.VersionIndex == s.VersionIndex && x.HandSlots.SequenceEqual(s.HandSlots)
                && x.DeckSlots.SequenceEqual(s.DeckSlots) && x.DeckOrder.SequenceEqual(s.DeckOrder)),
            "hidden cards and private lists cannot change the public draw");
        var versions = Archetypes.VersionLists(x.ArchetypeIndex);
        string reveal = versions.SelectMany(v => v.Cards).Select(r => r.Id).First(id =>
            candidates[row].Contains(id) && !versions[x.VersionIndex].Cards.Any(r => r.Id == id));
        Entity.FromCard(a.Player2, Cards.FromId(reveal),
            new EntityData { [SabberStoneCore.Enums.GameTag.ZONE] = (int)SabberStoneCore.Enums.Zone.GRAVEYARD }, a.Player2.GraveyardZone);
        MechanicProof.Check(versions[Draw(a, first).VersionIndex].Cards.Any(r => r.Id == reveal),
            "a public reveal excludes the previously drawn version");
        // 对手暗区比任何一套版本都大：不再按无解拒绝，降级到池最大的尽力版本，差额按它自己的牌表行有放回抽补。
        Game full = Make(ids[0], 50);
        WorldSample degraded = WorldSampler.Sample(full, full.Player2, belief, Enumerable.Repeat("CS2_168", 50).ToArray(),
            7, strictPool: true, out WorldAccount fullAccount);
        MechanicProof.Check(fullAccount.Failure == null && fullAccount.Degraded
            && fullAccount.PoolSize < fullAccount.Demand && fullAccount.DegradedSlots == fullAccount.Demand - fullAccount.PoolSize
            && degraded.KeepShort == 0,
            $"a hidden zone larger than every version list degrades to the largest-pool version and fills the shortfall ({fullAccount.Summary()})");

        // 打出职业键对不上的英雄牌（NEUTRAL 的孤胆游侠雷诺）后，候选仍按开局职业（BaseClass）取：
        // 同种子换英雄前后的世界逐槽一致，搜索不会因为换英雄把后半局的每个决定作废成退回。
        Game heroGame = Make(ids[0]);
        WorldSample before = Draw(heroGame, first);
        var reno = (Hero)Entity.FromCard(heroGame.Player2, Cards.FromId("WW_0700"));
        Generic.PlayHero(heroGame.Player2, heroGame, reno, null, 0);
        MechanicProof.Check(heroGame.Player2.BaseClass != heroGame.Player2.Hero.Card.Class
            && heroGame.Player2.Hero.Card.Id == "WW_0700", "the played hero card is a neutral hero over a class deck");
        WorldSample after = Draw(heroGame, first);
        MechanicProof.Check(after.ArchetypeIndex == before.ArchetypeIndex && after.ArchetypeIndex == Archetypes.IndexOf(deck.Archetype),
            $"archetype stays on the deck class after a hero-card swap ({after.ArchetypeIndex} vs {before.ArchetypeIndex})");
        MechanicProof.Check(after.VersionIndex >= 0, $"a version is still drawn after a hero-card swap ({after.ArchetypeIndex}/{after.VersionIndex})");
        MechanicProof.Check(before.HandSlots.SequenceEqual(after.HandSlots) && before.DeckSlots.SequenceEqual(after.DeckSlots),
            $"same seed draws slot-identical across the swap (hand {string.Join(",", before.HandSlots)} vs {string.Join(",", after.HandSlots)}, deck {string.Join(",", before.DeckSlots)} vs {string.Join(",", after.DeckSlots)})");
    }
}
