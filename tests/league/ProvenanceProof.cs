#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enchants;
using System.Collections;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// R2 来路设全（V2 第 5 步）：游戏生成的每一张实体（开局牌库和硬币除外）都带来路标记，搜索按来路在真池里重抽。
// 检查分五路：
// 1. 运行时剧本——发现、随机卡、复制手牌、复制牌库、复制场上（公开区）、随机变形、对方往我暗区写死塞牌（卧底小鬼
//    这类 AddCardTo 对方分支）：每个 resulting 的暗区实体 ProvenanceOf 不是 Opening，必然公开的带 KnownToOpponent，
//    开局牌库和硬币保持 Opening。
// 2. PoolFor 重抽——固定种子 1,000 次重抽，每张牌的次数和均匀期望对上（各自份额 ±5 个百分点，不是精确值）；
//    同种子逐张相同、异种子不同。
// 3. 池成员——重抽（和 PoolFor 本身）都在引擎那个效果自己的池里：发现池照引擎 GetFilter 的口径独立重算
//    （ClassOnly ∪ NonClass 扣掉来源，本职业可达面），RandomCard 照任务自己的过滤链独立重算。
// 4. 静态扫描——照 league-discover-event 的反射走法遍野猪池（wild.json + wild-patch.json）全部卡牌的任务树，
//    IL 里引用 Entity.FromCard / Generic.Copy / Generic.ChangeEntity（含 ChangeEntityBlock、CreateChoiceCards
//    这几个生成入口）的任务类型，不在 InstrumentedTaskTypes、也不在下面"审计过、本轮未布点"单列表里的就列出（fail loud）。
// 5. 变形——效果变形（Generic.ChangeEntity）把来路换成变形后的 Fixed，Install 的换装不换（采样器装世界走 Install，
//    它自己的换装不该被当成一次新的变形事件）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ProvenanceProof
{
    private const string Wisp = "CS2_231";        // 0 费 1/1
    private const string Raptor = "CS2_172";      // 2 费 3/2
    private const string Boar = "CS2_171";        // 1 费 1/1
    private const string Ogre = "CS2_200";        // 6 费 6/7

    // 第 4 路的单列表：会生成实体、但本轮不在布点清单里的任务类型（引擎既有效果，来路留 Opening，搜索里走残差）。
    // 每条写明出处；扫描看到表外的新类型会红，加卡先来这里记一条理由。
    private static readonly Dictionary<string, string> AuditedNotInstrumented = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["AddLackeyTask"] = "upstream lackey task; not instrumented this round",
        ["ActivateCapturedDeathrattleTask"] = "upstream captured-deathrattle task; not instrumented this round",
        ["CastRandomSpellTask"] = "upstream random-spell task; not instrumented this round",
        ["ChangeUnidentifiedTask"] = "upstream unidentified-item task; relabels through ChangeEntity's OnTransformed",
        ["DiscoverThenContinueTask"] = "offers are created by Generic.CreateChoiceCards; func recipes get provenance via DiscoverRealRules.PrepareDiscover, fixed offers stay a gap",
        ["GetCapturedCardTask"] = "upstream payload-release task; not instrumented this round",
        ["GetRandomPastLegendary"] = "SpecificTask nested task; not instrumented this round",
        ["PotionGenerating"] = "Kazakus potion task; not instrumented this round",
        ["RandomEntourageTask"] = "upstream entourage task; not instrumented this round",
        ["RandomMinionNumberTask"] = "upstream random-minion task; not instrumented this round",
        ["RandomMinionTask"] = "upstream random-minion task; not instrumented this round",
        ["RenonunceDarkness"] = "SpecificTask nested task; not instrumented this round",
        ["ReplaceHeroPower"] = "upstream hero-power task; not instrumented this round",
        ["ReplaceHeroTask"] = "upstream hero task; not instrumented this round",
        ["ReplaceTask"] = "upstream replace task; not instrumented this round",
        ["ReplaceWeaponTask"] = "upstream weapon task; not instrumented this round",
        ["RitualTask"] = "C'Thun ritual task; not instrumented this round",
        ["SpecificTask"] = "upstream specific tricks; not instrumented this round",
        ["SummonCopyTask"] = "upstream summon-copy task; not instrumented this round",
        ["SummonOpTask"] = "upstream opponent-summon task; not instrumented this round",
        ["WeaponTask"] = "upstream weapon task; not instrumented this round",
    };

    [GroupProof("league-provenance")]
    internal static void Run()
    {
        // 注册表先建：单独跑这一个 proof 时它还不存在（同 league-discover-event 的写法）。
        Proof.Check(Cards.All.Any(), "the card registry is built");

        int scenarioEntities = GeneratedEntitiesAreMarked();
        PoolForRedraws();
        TransformSwapsProvenance();
        StaticScan();

        Console.WriteLine("PASS league provenance: runtime scenarios mark every generated hidden entity, "
            + $"PoolFor redraws stay inside the engine's own pools ({scenarioEntities} scenario entities checked), "
            + "and the static scan holds every wild-pool entity-creating task type accounted for");
    }

    // ---------- 第 1 路：运行时剧本 ----------

    private static int GeneratedEntitiesAreMarked()
    {
        int checkedEntities = 0;

        // 发现：三张候选带 Discover 来路，选中的那张把手牌里的身份带过去。
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            p1.Choice = null;
            int handBefore = p1.HandZone.Count;
            Proof.Check(new DiscoverTask(DiscoverType.SPELL).Process(g, p1, p1.Hero, null, new TaskStack())
                == TaskState.COMPLETE, "the discover task completes");
            Choice choice = p1.Choice;
            Proof.Check(choice != null, "the discover opens a choice");
            List<IPlayable> offers = choice.Choices.Select(id => g.IdEntityDic[id]).ToList();
            Proof.Check(offers.Count == 3, "the discover offers three cards");
            foreach (IPlayable offer in offers)
            {
                Provenance provenance = HiddenZoneRules.ProvenanceOf(offer);
                Proof.Check(provenance.Kind == ProvenanceKind.Discover, "a discover offer carries Discover provenance");
                Proof.Check(provenance.P1 == p1.Hero.Card.AssetId, "a discover offer records its discover source card");
                Proof.Check(!HiddenZoneRules.KnownToOpponent(offer), "a discover offer is not known to the opponent");
                checkedEntities++;
            }
            Proof.Check(g.Process(ChooseTask.Pick(p1, offers[0].Id)), "picking the discover card is accepted");
            Proof.Check(offers[0].Zone == p1.HandZone && p1.HandZone.Count == handBefore + 1,
                "the picked card moved into the hand");
            Proof.Check(HiddenZoneRules.ProvenanceOf(offers[0]).Kind == ProvenanceKind.Discover,
                "the picked card keeps its Discover provenance in the hand");
        }

        // 随机卡：RandomCard 来路，过滤器记进 P1–P3（来源卡的 AssetId、类型/职业位、种族/稀有度/卡包全零）。
        IPlayable rolled;
        Provenance randomProvenance;
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            var stack = new TaskStack();
            Proof.Check(new RandomCardTask(CardType.MINION, CardClass.HUNTER).Process(g, p1, p1.Hero, null, stack)
                == TaskState.COMPLETE, "the random-card task completes");
            rolled = stack.Playables.Single();
            Generic.AddHandPhase(p1, rolled);
            randomProvenance = HiddenZoneRules.ProvenanceOf(rolled);
            Proof.Check(randomProvenance.Kind == ProvenanceKind.RandomCard, "a rolled card carries RandomCard provenance");
            Proof.Check(randomProvenance.P1 == p1.Hero.Card.AssetId,
                "a rolled card records the source card its pool excludes");
            Proof.Check(randomProvenance.P2 == (((int)CardType.MINION & 0xFF) | (((int)CardClass.HUNTER & 0xFF) << 8)),
                "a rolled card records type and class bits in P2");
            Proof.Check(randomProvenance.P3 == 0, "a rolled card without race/rarity/set filters records zeros in P3");
            Proof.Check(!HiddenZoneRules.KnownToOpponent(rolled), "a rolled card is not known to the opponent");
            checkedEntities++;
            SavePoolFixture(g, p1, randomProvenance, rolled);
        }

        // 复制手牌 / 复制牌库：FromHand / FromDeck，被复制方看不出是哪张被复制了（没有身份标记）。
        {
            var g = NewGame();
            Controller p1 = g.Player1;
            MechanicProof.SetHand(p1, Raptor);
            IPlayable handCard = p1.HandZone.Last(c => c.Card.Id == Raptor);
            IPlayable deckCard = p1.DeckZone.First();
            IPlayable handCopy = Generic.Copy(p1, p1.Hero, handCard, Zone.HAND);
            Provenance handProvenance = HiddenZoneRules.ProvenanceOf(handCopy);
            Proof.Check(handProvenance.Kind == ProvenanceKind.FromHand, "a copy of a hand card carries FromHand provenance");
            Proof.Check(!HiddenZoneRules.KnownToOpponent(handCopy), "a copy of a hand card is not known to the opponent");
            checkedEntities++;
            IPlayable deckCopy = Generic.Copy(p1, p1.Hero, deckCard, Zone.HAND);
            Provenance deckProvenance = HiddenZoneRules.ProvenanceOf(deckCopy);
            Proof.Check(deckProvenance.Kind == ProvenanceKind.FromDeck, "a copy of a deck card carries FromDeck provenance");
            Proof.Check(!HiddenZoneRules.KnownToOpponent(deckCopy), "a copy of a deck card is not known to the opponent");
            checkedEntities++;
        }

        // 复制公开区的随从进对方手牌：两边都知道是哪张（R1 第 1 条）→ Fixed + 身份标记。
        {
            var g = NewGame();
            Minion boardMinion = LeagueCardsProof.Summon(g, Wisp);
            IPlayable boardCopy = Generic.Copy(g.Player2, g.Player2.Hero, boardMinion, Zone.HAND);
            Provenance boardProvenance = HiddenZoneRules.ProvenanceOf(boardCopy);
            Proof.Check(boardProvenance.Kind == ProvenanceKind.Fixed
                && boardProvenance.P1 == Cards.FromId(Wisp).AssetId,
                "a copy of a public minion carries Fixed provenance naming the card");
            Proof.Check(HiddenZoneRules.KnownToOpponent(boardCopy),
                "a copy of a public minion into a hidden zone is known to the opponent");
            checkedEntities++;
        }

        // 对方效果往我暗区写死塞牌（卧底小鬼这类）：Fixed + 身份标记；塞给自己手牌的没有标记；开局牌库和硬币 Opening。
        {
            var g = NewGame();
            Controller p1 = g.Player1, p2 = g.Player2;
            var deckBefore = p2.DeckZone.Select(e => e.Id).ToHashSet();
            Proof.Check(new AddCardTo(Cards.FromId(Raptor), EntityType.OP_DECK).Process(g, p1, p1.Hero, null, new TaskStack())
                == TaskState.COMPLETE, "shuffling a written card into the opponent's deck completes");
            IPlayable shuffled = p2.DeckZone.Single(e => !deckBefore.Contains(e.Id));
            Provenance shuffledProvenance = HiddenZoneRules.ProvenanceOf(shuffled);
            Proof.Check(shuffledProvenance.Kind == ProvenanceKind.Fixed
                && shuffledProvenance.P1 == Cards.FromId(Raptor).AssetId,
                "the opponent-shuffled card carries Fixed provenance naming the card");
            Proof.Check(HiddenZoneRules.KnownToOpponent(shuffled),
                "the opponent-shuffled card is known to the player who shuffled it");
            checkedEntities++;

            int handBefore = p2.HandZone.Count;
            Proof.Check(new AddCardTo(Cards.FromId(Boar), EntityType.OP_HAND).Process(g, p1, p1.Hero, null, new TaskStack())
                == TaskState.COMPLETE, "adding a written card to the opponent's hand completes");
            IPlayable added = p2.HandZone.Last();
            Proof.Check(p2.HandZone.Count == handBefore + 1 && added.Card.Id == Boar, "the written card sits in the hand");
            Proof.Check(HiddenZoneRules.KnownToOpponent(added), "a written card added to the opponent's hand is known");
            checkedEntities++;

            Proof.Check(new AddCardTo(Cards.FromId(Boar), EntityType.HAND).Process(g, p1, p1.Hero, null, new TaskStack())
                == TaskState.COMPLETE, "adding a written card to the own hand completes");
            IPlayable ownAdd = p1.HandZone.Last();
            Proof.Check(HiddenZoneRules.ProvenanceOf(ownAdd).Kind == ProvenanceKind.Fixed,
                "a written card added to the own hand carries Fixed provenance");
            Proof.Check(!HiddenZoneRules.KnownToOpponent(ownAdd),
                "a written card added to the own hand is not known to the opponent");
            checkedEntities++;

            Proof.Check(HiddenZoneRules.ProvenanceOf(p2.DeckZone.First()).IsOpening,
                "an opening-deck card stays Opening");
            IPlayable coin = p2.HandZone.FirstOrDefault(c => c.Card.Id == "GAME_005");
            Proof.Check(coin != null && HiddenZoneRules.ProvenanceOf(coin).IsOpening, "the coin stays Opening");
        }

        return checkedEntities;
    }

    // ---------- 第 2、3 路：PoolFor 重抽 ----------

    // 第 1 路随机卡剧本的世界夹具，第 3 路接着用它核对池成员。
    private static Game _poolFixtureGame;
    private static Controller _poolFixtureOwner;
    private static Provenance _poolFixtureProvenance;
    private static IPlayable _poolFixtureRolled;

    private static void SavePoolFixture(Game game, Controller owner, Provenance provenance, IPlayable rolled)
    {
        _poolFixtureGame = game; _poolFixtureOwner = owner; _poolFixtureProvenance = provenance; _poolFixtureRolled = rolled;
    }

    private static void PoolForRedraws()
    {
        // FromDeck：池就是牌库当时的牌（重名两张是两份权重）；固定种子重抽 1,000 次，每张牌的份额在均匀期望
        // ±5 个百分点内（不是精确值）；同种子逐张相同、异种子不同。
        var deck = new List<Card>();
        foreach (var pair in new[] { (Wisp, 8), (Raptor, 8), (Boar, 7), (Ogre, 7) })
            for (int i = 0; i < pair.Item2; i++) deck.Add(Cards.FromId(pair.Item1));
        var g = NewGame(deck, deck);
        Controller p1 = g.Player1;
        var fromDeck = new Provenance(ProvenanceKind.FromDeck);
        IReadOnlyList<Card> pool = ProvenancePools.PoolFor(g, p1, fromDeck);
        Proof.Check(pool.Count == p1.DeckZone.Count && pool.Count > 0, "the FromDeck pool lists the deck's current cards");
        var expectedShares = pool.GroupBy(c => c.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count());
        List<Card> sameSeed = null;
        foreach (int seed in new[] { 11, 11, 12 })
        {
            var rng = new Random(seed);
            var draws = Enumerable.Range(0, 1000).Select(_ => pool[rng.Next(pool.Count)]).ToList();
            if (sameSeed != null && seed == 11)
                Proof.Check(draws.SequenceEqual(sameSeed), "the same seed redraws the same sequence");
            if (seed == 11) sameSeed = draws;
            if (seed == 12)
                Proof.Check(!draws.SequenceEqual(sameSeed), "a different seed draws a different sequence");
        }
        foreach (var group in sameSeed.GroupBy(c => c.Id, StringComparer.Ordinal))
        {
            double expected = 1000.0 * expectedShares[group.Key] / pool.Count;
            Proof.Check(Math.Abs(group.Count() - expected) <= 50.0,
                $"uniform FromDeck redraw: {group.Key} drawn {group.Count()}/1000 against expected {expected:F1} (±5pp)");
        }

        // FromHand / Fixed / Opening：区域当时的牌、那一张、空表（Opening 不重抽，采样器留真牌）。
        var fromHand = ProvenancePools.PoolFor(g, p1, new Provenance(ProvenanceKind.FromHand));
        Proof.Check(fromHand.Select(c => c.AssetId).SequenceEqual(p1.HandZone.Select(c => c.Card.AssetId)),
            "the FromHand pool lists the hand's current cards");
        var fixedPool = ProvenancePools.PoolFor(g, p1, new Provenance(ProvenanceKind.Fixed, Cards.FromId(Raptor).AssetId));
        Proof.Check(fixedPool.Count == 1 && fixedPool[0].AssetId == Cards.FromId(Raptor).AssetId,
            "the Fixed pool is the one card");
        Proof.Check(ProvenancePools.PoolFor(g, p1, default).Count == 0,
            "the Opening provenance redraws nothing");

        // 发现：池 = 引擎真实发现池（发现者本职业可达面，扣来源），重抽都在里面；独立重算的口径一致。
        CardClass discoverClass = p1.BaseClass != CardClass.NEUTRAL ? p1.BaseClass : p1.HeroClass;
        var discoverProvenance = new Provenance(ProvenanceKind.Discover, p1.Hero.Card.AssetId);
        IReadOnlyList<Card> discoverPool = ProvenancePools.PoolFor(g, p1, discoverProvenance);
        Proof.Check(discoverPool.Count > 0, "the discover pool is not empty");
        var matchPool = Cards.RandomPool(g, PoolDestination.Hand, null);
        var reach = matchPool.ClassOnly(discoverClass).Concat(matchPool.NonClass(discoverClass))
            .Where(c => !c.IsSameCardAs(p1.Hero.Card)).Select(c => c.AssetId).ToHashSet();
        Proof.Check(discoverPool.All(c => reach.Contains(c.AssetId)),
            "the discover pool is the engine's own discover reach for the class");
        var rngDiscover = new Random(5);
        var seen = new HashSet<int>();
        for (int i = 0; i < 3000; i++)
        {
            Card redrawn = discoverPool[rngDiscover.Next(discoverPool.Count)];
            Proof.Check(reach.Contains(redrawn.AssetId), "every discover redraw stays inside the engine's discover pool");
            seen.Add(redrawn.AssetId);
        }
        Proof.Check(seen.Count > 50, "the discover redraws cover the pool");

        // RandomCard：池 = 任务自己的过滤链（类型/职业，扣来源）；第 1 路剧本掷出的那张在里面。
        IReadOnlyList<Card> randomPool = ProvenancePools.PoolFor(_poolFixtureGame, _poolFixtureOwner, _poolFixtureProvenance);
        Card? randomSource = _poolFixtureProvenance.P1 != 0 ? Cards.FromAssetId(_poolFixtureProvenance.P1) : null;
        var fixturePool = Cards.RandomPool(_poolFixtureGame, PoolDestination.Hand, null);
        var expectedRandom = fixturePool.All
            .Where(c => c.Type == CardType.MINION && fixturePool.InClass(c, CardClass.HUNTER)
                && !c.IsQuest && c[GameTag.QUEST] == 0 && (randomSource == null || !c.IsSameCardAs(randomSource)))
            .Select(c => c.AssetId).ToHashSet();
        Proof.Check(randomPool.Count > 0 && randomPool.All(c => expectedRandom.Contains(c.AssetId)),
            "the RandomCard pool is the task's own filter over the match pool");
        Proof.Check(expectedRandom.Contains(_poolFixtureRolled.Card.AssetId),
            "the rolled card sits inside its own provenance pool");
    }

    // ---------- 第 5 路：变形 ----------

    private static void TransformSwapsProvenance()
    {
        // 效果变形（Generic.ChangeEntity）把来路换成变形后的 Fixed；随机变形（TransformMinionTask）同样换来路。
        var g = NewGame();
        Controller p1 = g.Player1;
        MechanicProof.SetHand(p1, Wisp);
        IPlayable handMinion = p1.HandZone.Single(c => c.Card.Id == Wisp);
        Proof.Check(HiddenZoneRules.ProvenanceOf(handMinion).IsOpening, "a dealt hand card opens");
        Proof.Check(Generic.ChangeEntity(p1, handMinion, Cards.FromId(Raptor), true, intercept: false) != null,
            "the effect transform runs");
        IPlayable transformed = g.IdEntityDic[handMinion.Id];
        Provenance relabelled = HiddenZoneRules.ProvenanceOf(transformed);
        Proof.Check(relabelled.Kind == ProvenanceKind.Fixed && relabelled.P1 == Cards.FromId(Raptor).AssetId,
            "an effect transform relabels the provenance to the transformed card");
        Proof.Check(transformed.Card.Id == Raptor && transformed.Zone == p1.HandZone,
            "the transform keeps the entity and its hand slot");

        // 随机变形走 TransformMinionTask → ChangeEntity，来路换成它自己的费用桶变形池（spec §4；设计 2026-12-18）。
        var g2 = NewGame();
        Controller q = g2.Player1;
        MechanicProof.SetHand(q, Wisp);
        Proof.Check(new TransformMinionTask(EntityType.HAND, 0).Process(g2, q, q.Hero, null, new TaskStack())
            == TaskState.COMPLETE, "the random transform completes");
        IPlayable randomTransformed = q.HandZone.Single();
        Provenance randomRelabelled = HiddenZoneRules.ProvenanceOf(randomTransformed);
        Proof.Check(randomTransformed is Minion && randomTransformed.Zone == q.HandZone,
            "the random transform kept a minion in the hand");
        Proof.Check(!randomRelabelled.IsOpening && randomRelabelled.Kind == ProvenanceKind.Transform
            && randomRelabelled.P1 == 0   // 费用桶：变形前那张 Wisp 是 0 费，CostChange 0
            && randomRelabelled.P2 == q.Hero.Card.AssetId,   // 来源卡（变形池排除它）
            "a random transform relabels the provenance to its own cost-bucket transform pool");

        // Install 的换装不换：对手手里的 FromHand 复制被世界重抽成别的牌，来路保持 FromHand（不是新牌的 Fixed）。
        var g3 = NewGame();
        Controller mine = g3.Player1, theirs = g3.Player2;
        MechanicProof.SetHand(mine, Raptor);
        IPlayable inMyHand = mine.HandZone.Last(c => c.Card.Id == Raptor);
        IPlayable theirCopy = Generic.Copy(theirs, theirs.Hero, inMyHand, Zone.HAND);
        Proof.Check(HiddenZoneRules.ProvenanceOf(theirCopy).Kind == ProvenanceKind.FromHand
            && !HiddenZoneRules.KnownToOpponent(theirCopy), "the stolen copy sits in the opponent's hand as FromHand");
        int theirPosition = theirCopy.ZonePosition;

        var clone = g3.CloneForSimulation(3);
        Controller cloneTheirs = clone.Player2;
        IPlayable cloneCopy = clone.IdEntityDic[theirCopy.Id];
        int slot = cloneTheirs.HandZone.ToList().FindIndex(e => e.Id == cloneCopy.Id);
        Proof.Check(slot >= 0, "the copied card sits in the opponent's hand in the clone");
        var sample = new WorldSample
        {
            HandSlots = new Card?[cloneTheirs.HandZone.Count],
            SecretSlots = new Card?[cloneTheirs.SecretZone.Count],
            DeckSlots = new Card?[cloneTheirs.DeckZone.Count],
            ResidualEntityIds = Array.Empty<int>(),
        };
        sample.HandSlots[slot] = Cards.FromId(Ogre);
        HiddenZoneRules.Install(clone, cloneTheirs, sample);
        IPlayable installed = clone.IdEntityDic[cloneCopy.Id];
        Proof.Check(installed.Card.Id == Ogre && installed.ZonePosition == theirPosition,
            "the install swapped the slot's definition and kept the position");
        Provenance afterInstall = HiddenZoneRules.ProvenanceOf(installed);
        Proof.Check(afterInstall.Kind == ProvenanceKind.FromHand,
            "the install relabel does not swap the provenance (no Fixed to the installed card)");
    }

    // ---------- 第 4 路：静态扫描 ----------

    private static void StaticScan()
    {
        var instrumented = new HashSet<System.Type>(ProvenancePools.InstrumentedTaskTypes);
        var rows = LeagueFacts.Cards.Overlay.Cards.Concat(LeagueFacts.Patch.Overlay.Cards).ToArray();
        Proof.Check(rows.Length > 0, "the league facts carry rows");
        var creators = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal); // type name -> card ids
        var graphTypes = new HashSet<System.Type>();
        foreach (var row in rows)
        {
            Card card = LeagueFacts.TryGetCorrected(row.CardId, out Card corrected) ? corrected : Cards.FromId(row.CardId);
            if (card == null || !card.Implemented) continue;
            var tasks = new List<object>();
            Walk(card.Power, new HashSet<object>(), tasks);
            foreach (object task in tasks)
            {
                System.Type type = task.GetType();
                graphTypes.Add(type);
                if (instrumented.Contains(type) || !CreatesEntities(type)) continue;
                if (!creators.TryGetValue(type.Name, out var ids)) creators[type.Name] = ids = new HashSet<string>(StringComparer.Ordinal);
                ids.Add(row.CardId);
            }
        }
        var unaccounted = creators.Keys.Where(name => !AuditedNotInstrumented.ContainsKey(name))
            .OrderBy(name => name, StringComparer.Ordinal).ToList();
        Proof.Check(unaccounted.Count == 0, "entity-creating task types outside the instrumented list: "
            + string.Join("; ", unaccounted.Select(name => name + " (in "
                + string.Join(", ", creators[name].OrderBy(id => id, StringComparer.Ordinal).Take(5)) + ")")));
        var accounted = creators.Keys.Count(name => AuditedNotInstrumented.ContainsKey(name));
        Console.WriteLine($"PASS league provenance scan: {rows.Length} wild-pool rows walked, "
            + $"{graphTypes.Count} task types seen, {instrumented.Count(t => graphTypes.Contains(t))} instrumented types in graphs, "
            + $"{accounted} audited not-instrumented creator types, {creators.Count} creators all accounted for");
    }

    // ---------- IL：这个任务类型自己会生成实体吗 ----------

    private static readonly IReadOnlyDictionary<short, OperandType> OperandTable = BuildOperandTable();

    private static IReadOnlyDictionary<short, OperandType> BuildOperandTable()
    {
        var table = new Dictionary<short, OperandType>();
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            if (field.GetValue(null) is OpCode op && !table.ContainsKey(op.Value)) table[op.Value] = op.OperandType;
        return table;
    }

    private static bool CreatesEntities(System.Type type)
    {
        if (_creatorCache.TryGetValue(type, out bool cached)) return cached;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;
        bool creates = type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags))
            .Any(method => ReferencesEntityCreation(type.Module, method));
        _creatorCache[type] = creates;
        return creates;
    }

    private static readonly Dictionary<System.Type, bool> _creatorCache = new Dictionary<System.Type, bool>();

    // call (0x28) / callvirt (0x6F) / newobj (0x73) / calli (0x29) 的 token 指向生成入口吗。
    private static bool ReferencesEntityCreation(Module module, MethodBase method)
    {
        byte[] il;
        try { il = method.GetMethodBody()?.GetILAsByteArray(); }
        catch { return false; }
        if (il == null) return false;
        for (int offset = 0; offset < il.Length;)
        {
            bool twoByte = il[offset] == 0xFE && offset + 1 < il.Length;
            short code = twoByte ? (short)(0xFE00 | il[offset + 1]) : il[offset];
            int operandStart = offset + (twoByte ? 2 : 1);
            if (code == 0x28 || code == 0x29 || code == 0x6F || code == 0x73)
            {
                if (operandStart + 4 > il.Length) return false;
                int token = BitConverter.ToInt32(il, operandStart);
                if (IsGenerationEntry(module, token)) return true;
                offset = operandStart + 4;
                continue;
            }
            if (!OperandTable.TryGetValue(code, out OperandType operandType)) { offset = operandStart; continue; }
            switch (operandType)
            {
                case OperandType.InlineNone: offset = operandStart; break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar: offset = operandStart + 1; break;
                case OperandType.InlineVar: offset = operandStart + 2; break;
                case OperandType.InlineI8:
                case OperandType.InlineR: offset = operandStart + 8; break;
                case OperandType.InlineSwitch:
                    int pairs = operandStart + 4 <= il.Length ? BitConverter.ToInt32(il, operandStart) : 0;
                    offset = operandStart + 4 + pairs * 4; break;
                default: offset = operandStart + 4; break;
            }
            if (offset < operandStart) return false; // 坏流防呆：正常 IL 不会走到
        }
        return false;
    }

    // 生成入口：Entity.FromCard、Generic.Copy、Generic.ChangeEntity（含 ChangeEntityBlock 的 getter——
    // 变形一族走它）、Generic.CreateChoiceCards / CreateChoice（选择候选的生成口）。
    private static bool IsGenerationEntry(Module module, int token)
    {
        MemberInfo member;
        try { member = module.ResolveMethod(token); }
        catch
        {
            try { member = module.ResolveMember(token); }
            catch { return false; }
        }
        System.Type declaring = member.DeclaringType;
        if (declaring == null) return false;
        string owner = declaring.Name, name = member.Name;
        return owner == "Entity" && name == "FromCard"
            || owner == "Generic" && (name == "Copy" || name == "ChangeEntity"
                || name == "ChangeEntityBlock" || name == "get_ChangeEntityBlock"
                || name == "CreateChoiceCards" || name == "get_CreateChoiceCards"
                || name == "CreateChoice" || name == "get_CreateChoice");
    }

    // ---------- 反射遍历任务树（照 league-discover-event 的走法） ----------

    private static void Walk(object node, HashSet<object> visited, List<object> found)
    {
        if (node == null || !visited.Add(node)) return;
        if (node is ISimpleTask) found.Add(node);
        // SuspendableTask 的步骤登记在 EffectFrameRecipes 的注册表里，按配方键取回。
        if (node is SuspendableTask suspended) Follow(EffectFrameRecipes.Resolve(suspended.RecipeKey), visited, found);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        for (System.Type type = node.GetType(); type != null && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(flags))
            {
                if (field.IsStatic) continue;
                Follow(field.GetValue(node), visited, found);
            }
            foreach (var property in type.GetProperties(flags))
            {
                if (property.GetIndexParameters().Length > 0 || !property.CanRead || property.GetMethod == null
                    || property.GetMethod.IsStatic) continue;
                try { Follow(property.GetValue(node), visited, found); }
                catch (TargetInvocationException) { /* a getter that needs live state is not part of the task graph */ }
            }
        }
    }

    private static void Follow(object value, HashSet<object> visited, List<object> found)
    {
        if (value == null || value is string) return;
        if (value is Power || value is ISimpleTask || value is Trigger || value is LocationActivation)
        {
            Walk(value, visited, found);
            return;
        }
        if (value is IEnumerable enumerable)
            foreach (object item in enumerable) Follow(item, visited, found);
    }

    // ---------- 局面 ----------

    private static Game NewGame(List<Card>? deck1 = null, List<Card>? deck2 = null)
    {
        deck1 ??= Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList();
        deck2 ??= Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList();
        var game = new Game(new GameConfig
        {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1Deck = deck1.ToList(), Player2Deck = deck2.ToList(),
        });
        game.StartGame();
        return game;
    }
}
