using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

// 引擎的隐藏区机制（Actions/HiddenZoneRules.cs，搜索抽世界 value-network V2 第 5 步，
// 设计 2026-12-18 §3 R1 能知道的身份、§5 R3 槽位上能知道的状态、§7 装进副本）。这里钉住：
// 两种持久标记（KnownToOpponent 身份、PositionKnownToOpponent 位置）和来路都存 Game 级的 HiddenInfo
// （键是实体号，不放 tag——REVEALED 是协议显示标记），CloneForSimulation 之后都在；
// 三条设标记规则各一例：公开区域回暗区（场上随从回手，标记布在移回手牌的路径上）、公开效果定死生成进对方
// 暗区的牌（强力裁决 CAP_404 洗进去的卧底小鬼，标记布在 AddCardTo 的对方牌库分支——组 B）、抽进手牌的什么都没有；
// Install（模拟器的唯一入口）装进副本之后实体号、区域、张数不变，手牌位置不变，换上的槽真是那张牌，
// 身份标记的牌跟着走到洗到的槽（手牌留真槽），位置标记的牌库牌还在那一张，残差槽是真牌，
// 根方三个区逐张没动，根方观察编码装前装后一字不差；静默重排不改 OrderOfPlay、不重开 DECK 触发器
// （被绑的大法师 JAIL_974 的友方死亡计数器不重触发）；效果变形把来路换成变形的（OnTransformed 换成
// Fixed 的新定义、标记按 R1 重判）而 Install 的换装不换（_installing 置位跳过）；R3 的分岔：手牌原地换
// 带状态（removeEnchantments: false，新牌接手槽上的费用修饰），牌库换的不带（true）；
// 核对失败抛 InvalidOperationException 且抛在动手之前（装不上去的样本什么都没改）。
// 依赖别组的布点才成立的断言（报告里列了）：规则 1 的移回手牌标记、规则 2 的 AddCardTo 标记、
// Generic.ChangeEntity 里的 OnTransformed 回调（三处都在 Generic.cs，组 B 的文件）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HiddenZonesProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    // 打牌不挑座位（LeagueCardsProof.Play 只对一号玩家）：顶满法力、找合法打出、过。
    private static void PlayFor(Game game, Controller player, string id, int target = -1)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        IPlayable source = player.HandZone.First(c => c.Card.Id == id);
        PlayerTask task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    private static bool EndTurn(Game game, Controller player) => game.Process(EndTurnTask.Any(player));

    private static int IndexOf(DeckZone deck, int id)
    {
        for (int i = 0; i < deck.Count; i++)
            if (deck[i].Id == id) return i;
        return -1;
    }

    private static List<(int Id, int Asset)> ZoneList<T>(Zone<T> zone) where T : IPlayable
    {
        var list = new List<(int Id, int Asset)>(zone.Count);
        for (int i = 0; i < zone.Count; i++)
            list.Add((zone[i].Id, zone[i].Card.AssetId));
        return list;
    }

    private static WorldSample Blank(Controller them) => new WorldSample
    {
        HandSlots = new Card[them.HandZone.Count],
        DeckSlots = new Card[them.DeckZone.Count],
        SecretSlots = new Card[them.SecretZone.Count],
    };

    private static void ThrowsInstall(Game world, Controller them, WorldSample sample, string what)
    {
        string before = world.Hash();
        bool threw = false;
        try
        {
            HiddenZoneRules.Install(world, them, sample);
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }
        Check(threw, $"Install throws an InvalidOperationException on {what}");
        Check(world.Hash() == before, $"a rejected sample ({what}) changed nothing");
    }

    [GroupProof("league-hidden-zones")]
    internal static void Run()
    {
        MarksAndProvenanceSurviveClone();
        MarksSurviveASimulationClone();
        MarkingRules();
        InstallRebuildsTheWorld();
        InstallThrowsOnBadSamples();
        SilentReorderIsSilent();
        TransformVsInstallProvenance();
        CostModificationFollowsTheSlot();
        InstallSkipsHandEntryHooksAndCarriesOrderOfPlay();
        Console.WriteLine("PASS league hidden zones: the two persistent marks and the provenance live in Game-level"
            + " HiddenInfo keyed by entity id and all of them survive CloneForSimulation and a snapshot round-trip;"
            + " the three marking rules are pinned (a minion returned from the board to the hand is identity-marked,"
            + " cards a public effect fixes into the enemy deck are identity-marked, a card drawn from the deck carries nothing);"
            + " Install relabels the sampled slots in place (entity ids, zones, counts and hand positions unchanged,"
            + " identity marks travel with their card to the shuffled deck slot, position-marked and residual slots keep the true card,"
            + " the root player's three zones and observation encoding are untouched);"
            + " the silent deck/secret reorder changes no OrderOfPlay and does not re-open a DECK trigger;"
            + " an effect transform re-stamps the provenance through OnTransformed while Install's relabel keeps it;"
            + " a relabelled hand card takes over the slot's cost modification (removeEnchantments: false)"
            + " and a relabelled deck card drops it (true);"
            + " the hand-entry hooks (the Osk roll, the Schism split, hand progress) run on a real change"
            + " but are skipped during an install (no definition drift, no hand-size change),"
            + " and a cross-type deck relabel goes through a fresh entity that carries the old entity's OrderOfPlay;"
            + " and Install throws before it touches anything on a sample with wrong slot counts,"
            + " a non-permutation order, a moved position mark, a redrawn marked or residual slot,"
            + " or a cross-type secret slot");
    }

    // 两种标记和来路 CloneForSimulation 之后都在：Game.HiddenInfo 在拷贝构造里整表带走，键是实体号。
    private static void MarksAndProvenanceSurviveClone()
    {
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        IPlayable marked = game.Player1.HandZone[0];
        var provenance = new Provenance(ProvenanceKind.RandomCard, 12345, 7, 9);
        HiddenZoneRules.SetKnownToOpponent(marked);
        HiddenZoneRules.SetPositionKnownToOpponent(marked);
        HiddenZoneRules.SetProvenance(marked, provenance);
        IPlayable unmarked = game.Player1.HandZone[1];
        Check(!HiddenZoneRules.KnownToOpponent(unmarked) && !HiddenZoneRules.PositionKnownToOpponent(unmarked)
            && HiddenZoneRules.ProvenanceOf(unmarked).IsOpening,
            "an unmarked card reads false/false and Opening provenance");

        Game clone = game.CloneForSimulation(12345);
        IPlayable clonedMarked = clone.IdEntityDic[marked.Id];
        Check(HiddenZoneRules.KnownToOpponent(clonedMarked), "the identity mark survives CloneForSimulation");
        Check(HiddenZoneRules.PositionKnownToOpponent(clonedMarked), "the position mark survives CloneForSimulation");
        Provenance cloned = HiddenZoneRules.ProvenanceOf(clonedMarked);
        Check(cloned.Kind == ProvenanceKind.RandomCard && cloned.P1 == 12345 && cloned.P2 == 7 && cloned.P3 == 9,
            $"the provenance survives the clone with all its fields ({cloned.Kind}/{cloned.P1}/{cloned.P2}/{cloned.P3})");
        IPlayable clonedUnmarked = clone.IdEntityDic[unmarked.Id];
        Check(!HiddenZoneRules.KnownToOpponent(clonedUnmarked) && !HiddenZoneRules.PositionKnownToOpponent(clonedUnmarked)
            && HiddenZoneRules.ProvenanceOf(clonedUnmarked).IsOpening,
            "an unmarked card stays unmarked in the clone");

        // 快照同理：schema 是闭合白名单，HiddenInfo / Entry / Provenance / ProvenanceKind 没登记的话，带标记或来路的
        // 对局一存快照就抛 NotSupportedException（2026-12-18 sideboard、league-mage 的 smoke 都这样倒过）。
        Game loaded = Game.LoadSnapshot(game.SaveSnapshot());
        IPlayable loadedMarked = loaded.IdEntityDic[marked.Id];
        Check(HiddenZoneRules.KnownToOpponent(loadedMarked) && HiddenZoneRules.PositionKnownToOpponent(loadedMarked),
            "the two marks survive a snapshot round-trip");
        Provenance reloaded = HiddenZoneRules.ProvenanceOf(loadedMarked);
        Check(reloaded.Kind == ProvenanceKind.RandomCard && reloaded.P1 == 12345 && reloaded.P2 == 7 && reloaded.P3 == 9,
            $"the provenance survives a snapshot round-trip with all its fields ({reloaded.Kind}/{reloaded.P1}/{reloaded.P2}/{reloaded.P3})");
        IPlayable loadedUnmarked = loaded.IdEntityDic[unmarked.Id];
        Check(!HiddenZoneRules.KnownToOpponent(loadedUnmarked) && !HiddenZoneRules.PositionKnownToOpponent(loadedUnmarked)
            && HiddenZoneRules.ProvenanceOf(loadedUnmarked).IsOpening, "an unmarked card stays unmarked after the round-trip");
    }

    // ⑩ 隐藏区的两种标记和来路，连同实体的区域、区里位置和 OrderOfPlay，都熬过一次模拟克隆：
    // 按实体号逐个比对原局和副本，设了标记的四张（场上、手牌、牌库、奥秘）一个没变，没设的对照也没变。
    private static void MarksSurviveASimulationClone()
    {
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        Controller me = game.Player1;
        Minion board = LeagueCardsProof.Summon(game, "CS2_168");
        LeagueCardsProof.SetHand(game, me, "CS2_168", "CS2_168", "DMF_236");
        LeagueCardsProof.Play(game, "DMF_236");
        IPlayable hand = me.HandZone[0];
        IPlayable control = me.HandZone[1];
        IPlayable deckCard = me.DeckZone[0];
        IPlayable secret = me.SecretZone[0];
        Check(board.Zone.Type == Zone.PLAY && hand.Zone.Type == Zone.HAND && deckCard.Zone.Type == Zone.DECK
            && secret.Zone.Type == Zone.SECRET, "the setup puts one entity in each of the four zones");

        var marked = new (string Name, IPlayable Card, Provenance Provenance)[]
        {
            ("board", board, new Provenance(ProvenanceKind.Summon, 0, 0, 0)),
            ("hand", hand, new Provenance(ProvenanceKind.RandomCard, 12345, 7, 9)),
            ("deck", deckCard, new Provenance(ProvenanceKind.Discover, 42, 3, 4)),
            ("secret", secret, new Provenance(ProvenanceKind.Fixed, secret.Card.AssetId)),
        };
        foreach (var (_, card, provenance) in marked)
        {
            HiddenZoneRules.SetKnownToOpponent(card);
            HiddenZoneRules.SetPositionKnownToOpponent(card);
            HiddenZoneRules.SetProvenance(card, provenance);
        }
        Check(marked.All(m => HiddenZoneRules.KnownToOpponent(m.Card) && HiddenZoneRules.PositionKnownToOpponent(m.Card)
                && !HiddenZoneRules.ProvenanceOf(m.Card).IsOpening),
            "all three marks are set on every marked entity before the clone");
        Check(board.OrderOfPlay != secret.OrderOfPlay,
            "the setup gives the board minion and the secret distinct OrderOfPlay values");
        Check(!HiddenZoneRules.KnownToOpponent(control) && !HiddenZoneRules.PositionKnownToOpponent(control)
            && HiddenZoneRules.ProvenanceOf(control).IsOpening, "the control entity carries no marks");

        var tracked = new List<(string Name, IPlayable Card)> { ("control", control) };
        tracked.AddRange(marked.Select(m => (m.Name, m.Card)));
        var before = tracked.Select(t => (
            Name: t.Name,
            Id: t.Card.Id,
            Known: HiddenZoneRules.KnownToOpponent(t.Card),
            PositionKnown: HiddenZoneRules.PositionKnownToOpponent(t.Card),
            Provenance: HiddenZoneRules.ProvenanceOf(t.Card),
            OrderOfPlay: t.Card.OrderOfPlay,
            ZonePosition: t.Card.ZonePosition,
            Zone: t.Card.Zone.Type)).ToArray();

        Game clone = game.CloneForSimulation(12345);
        foreach (var expected in before)
        {
            IPlayable cloned = clone.IdEntityDic[expected.Id];
            Check(HiddenZoneRules.KnownToOpponent(cloned) == expected.Known,
                $"{expected.Name} ({expected.Id}): the identity mark matches the original in the clone");
            Check(HiddenZoneRules.PositionKnownToOpponent(cloned) == expected.PositionKnown,
                $"{expected.Name} ({expected.Id}): the position mark matches the original in the clone");
            Provenance actual = HiddenZoneRules.ProvenanceOf(cloned);
            Check(actual.Kind == expected.Provenance.Kind && actual.P1 == expected.Provenance.P1
                && actual.P2 == expected.Provenance.P2 && actual.P3 == expected.Provenance.P3,
                $"{expected.Name} ({expected.Id}): the provenance matches the original in the clone"
                + $" ({actual.Kind}/{actual.P1}/{actual.P2}/{actual.P3} vs {expected.Provenance.Kind}/{expected.Provenance.P1}/{expected.Provenance.P2}/{expected.Provenance.P3})");
            Check(cloned.OrderOfPlay == expected.OrderOfPlay,
                $"{expected.Name} ({expected.Id}): OrderOfPlay is {cloned.OrderOfPlay} in the clone, expected {expected.OrderOfPlay}");
            Check(cloned.ZonePosition == expected.ZonePosition,
                $"{expected.Name} ({expected.Id}): ZonePosition is {cloned.ZonePosition} in the clone, expected {expected.ZonePosition}");
            Check(cloned.Zone.Type == expected.Zone,
                $"{expected.Name} ({expected.Id}): the zone is {cloned.Zone.Type} in the clone, expected {expected.Zone}");
        }
    }

    // 三条设标记规则各一例。布点写在生成和移动的路径上（Generic.cs，组 B）：规则 1 落在移回手牌块，
    // 规则 2 落在 AddCardTo 往对方牌库加写死牌的分支。
    private static void MarkingRules()
    {
        // 规则 1：从对方看得见的区域进入暗区——场上随从回手，对方还知道是哪张。
        Game game = LeagueCardsProof.NewGame(true, "ETC_076");
        Minion minion = LeagueCardsProof.Summon(game, "CS2_168");
        Check(!HiddenZoneRules.KnownToOpponent(minion), "a board minion carries no identity mark before it returns");
        LeagueCardsProof.Play(game, "ETC_076", minion.Id);
        Check(minion.Zone.Type == Zone.HAND, "Breakdance returns the friendly minion to the hand");
        Check(HiddenZoneRules.KnownToOpponent(minion),
            "rule 1: a minion returned from the board (a public zone) to the hand is identity-marked");

        // 规则 2：由公开的效果定死生成的牌——强力裁决把两张卧底小鬼洗进对手的牌库。
        game = LeagueCardsProof.NewGame(true, "CAP_404");
        LeagueCardsProof.Play(game, "CAP_404");
        List<IPlayable> gizmos = game.Player2.DeckZone.Where(c => c.Card.Id == "CAP_400t2t").ToList();
        Check(gizmos.Count == 2, $"the decree shuffles two spy gizmos into the enemy deck ({gizmos.Count})");
        Check(gizmos.All(g => HiddenZoneRules.KnownToOpponent(g)),
            "rule 2: cards a public effect fixes into the enemy deck are identity-marked");

        // 规则 3 的反面：抽进手牌的什么都没有（亮牌类的布点另行设标记，普通的抽不设）。
        game = LeagueCardsProof.NewGame(true, "CS2_168");
        IPlayable drawn = Generic.Draw(game.Player1);
        Check(drawn != null && drawn.Zone.Type == Zone.HAND, "a card is drawn into the hand");
        Check(!HiddenZoneRules.KnownToOpponent(drawn) && !HiddenZoneRules.PositionKnownToOpponent(drawn)
            && HiddenZoneRules.ProvenanceOf(drawn).IsOpening,
            "rule 3: a card drawn from the deck carries no marks and no provenance");
    }

    // 装一个抽好的世界。对手（them）有手牌、牌库（带卧底小鬼、被绑的大法师）、一个奥秘；
    // 根方是他们的对手，三个区逐张没动。
    private static void InstallRebuildsTheWorld()
    {
        List<Card> enemyDeck = Enumerable.Range(0, 30).Select(_ => Cards.FromId("CS2_168")).ToList();
        enemyDeck[12] = Cards.FromId("JAIL_974");   // 被绑的大法师：友方死亡计数的手牌进度卡，DECK 触发器在牌库里挂着
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), enemyDeck, new[] { "CAP_404" });
        Controller root = game.Player1, them = game.Player2;

        LeagueCardsProof.Play(game, "CAP_404");     // 根方的公开效果把写死的牌洗进对手的牌库
        Check(EndTurn(game, root), "root ends turn 1");
        LeagueCardsProof.SetHand(game, them, "DMF_236");
        PlayFor(game, them, "DMF_236");             // 对手挂一个奥秘
        Check(them.SecretZone.Count == 1, $"the secret is in play ({them.SecretZone.Count})");
        Check(EndTurn(game, them), "them ends turn 2");
        LeagueCardsProof.SetHand(game, them, "CS2_168", "CS2_120", "CS2_029");

        Game world = game.CloneForSimulation(987654321);
        Controller cloneThem = world.Player2;
        HandZone hand = cloneThem.HandZone;
        DeckZone deck = cloneThem.DeckZone;
        SecretZone secret = cloneThem.SecretZone;

        List<IPlayable> gizmos = deck.Where(c => c.Card.Id == "CAP_400t2t").ToList();
        Check(gizmos.Count == 2, "the two spy gizmos are in their deck");

        // 残差：真牌不在候选牌表并集里的槽——挑两张鱼人袭击者（开局发走的牌里混着硬币，不按下标挑）。
        List<IPlayable> residualPicks = deck.Where(c => c.Card.Id == "CS2_168").Take(2).ToList();
        Check(residualPicks.Count == 2, "two plain deck cards were picked as the residual slots");
        HashSet<int> residualIds = new HashSet<int>(residualPicks.Select(c => c.Id));

        // 暗区的标记：偷来的手牌（身份在、槽位不知道）、牌库里亮过位置的一张（不是残差、不是小鬼、不是大法师）。
        IPlayable handKnown = hand.First(c => c.Card.Id == "CS2_029");
        HiddenZoneRules.SetKnownToOpponent(handKnown);
        IPlayable deckPositioned = deck.First(c => c.Card.Id == "CS2_168" && !residualIds.Contains(c.Id));
        HiddenZoneRules.SetPositionKnownToOpponent(deckPositioned);
        int positionIndexBefore = IndexOf(deck, deckPositioned.Id);

        var sample = new WorldSample
        {
            HandSlots = new Card[hand.Count],
            DeckSlots = new Card[deck.Count],
            SecretSlots = new Card[secret.Count],
            ResidualEntityIds = residualIds.ToArray(),
            ArchetypeIndex = 3,
            VersionIndex = 1,
        };
        // 手牌：换第一槽（鱼人袭击者 → 小精灵），身份标记的手牌槽留 null（留在真槽）。
        sample.HandSlots[0] = Cards.FromId("CS2_231");
        // 奥秘：换成强化爆炸陷阱（同类型，SecretZone 只支持同类型换定义）。
        sample.SecretSlots[0] = Cards.FromId("AV_113t1");
        // 牌库：换掉三张普通牌；卧底小鬼（身份标记）、残差槽和位置标记的槽都留 null。
        Card[] replacements = { Cards.FromId("CS2_029"), Cards.FromId("CS2_120"), Cards.FromId("CS2_231") };
        var relabelled = new List<int>();
        int replacementIndex = 0;
        for (int i = 0; i < deck.Count && replacementIndex < replacements.Length; i++)
        {
            IPlayable entity = deck[i];
            if (residualIds.Contains(entity.Id) || entity.Card.Id == "CAP_400t2t"
                || entity.Id == deckPositioned.Id || entity.Card.Id == "JAIL_974") continue;
            sample.DeckSlots[i] = replacements[replacementIndex++];
            relabelled.Add(i);
        }
        Check(relabelled.Count == replacements.Length,
            $"three plain deck slots were picked for relabelling ({relabelled.Count})");
        // 换上的实体号先记下（重排之后槽位会换，断言按实体号走）。
        List<int> relabelledIds = relabelled.Select(i => deck[i].Id).ToList();

        // 重排：换两个普通下标（位置标记的不动）。order[i] = 现在排在 i 的实体装完之后坐的下标。
        int a = relabelled[0], b = relabelled[1];
        int[] deckOrder = Enumerable.Range(0, deck.Count).ToArray();
        deckOrder[a] = b;
        deckOrder[b] = a;
        sample.DeckOrder = deckOrder;
        var gizmoIndexBefore = gizmos.ToDictionary(g => g.Id, g => IndexOf(deck, g.Id));

        // 装之前的基准。
        byte[] observationBefore = Observation.Build(game, root, root.Options()).Bytes();
        List<(int Id, int Asset)> rootHand = ZoneList(root.HandZone);
        List<(int Id, int Asset)> rootDeck = ZoneList(root.DeckZone);
        List<(int Id, int Asset)> rootSecret = ZoneList(root.SecretZone);
        var handBefore = hand.Select(e => (e.Id, e.ZonePosition)).ToList();
        var deckIdsBefore = deck.Select(e => e.Id).ToList();
        var secretIdsBefore = secret.Select(e => e.Id).ToList();
        var oopBefore = deck.Concat<IPlayable>(secret).Select(e => (e.Id, e.OrderOfPlay)).ToList();
        IPlayable jail = deck.First(c => c.Card.Id == "JAIL_974");
        var jailTriggerBefore = jail.ActivatedTrigger;
        int jailProgressBefore = jail[GameTag.TAG_SCRIPT_DATA_NUM_1];
        Check(jailTriggerBefore != null, "the DECK trigger of the hand-progress card is armed in the clone (the check is not vacuous)");

        HiddenZoneRules.Install(world, cloneThem, sample);

        // 张数、实体号、手牌位置不变。
        Check(hand.Select(e => (e.Id, e.ZonePosition)).SequenceEqual(handBefore),
            "the hand holds the same entities at the same positions");
        Check(deck.Select(e => e.Id).OrderBy(id => id).SequenceEqual(deckIdsBefore.OrderBy(id => id)),
            "the deck holds the same entities (reordered)");
        Check(secret.Select(e => e.Id).OrderBy(id => id).SequenceEqual(secretIdsBefore.OrderBy(id => id)),
            "the secret zone holds the same entities");

        // 换上的槽真是那张牌；留着的槽还是真牌。
        Check(hand[0].Card.AssetId == Cards.FromId("CS2_231").AssetId, "hand slot 0 holds the sampled card");
        Check(secret[0].Card.Id == "AV_113t1", "the secret slot holds the sampled secret");
        for (int k = 0; k < relabelled.Count; k++)
            Check(world.IdEntityDic[relabelledIds[k]].Card.AssetId == replacements[k].AssetId,
                $"the relabelled entity {relabelledIds[k]} holds the sampled card {replacements[k].Id}");

        // 身份标记跟着牌走：手牌留真槽；牌库的走到洗到的那个槽，标记一个没丢。
        IPlayable handKnownAfter = hand.First(c => c.Card.Id == "CS2_029");
        Check(handKnownAfter.Id == handKnown.Id && handKnownAfter.ZonePosition == handKnown.ZonePosition
            && HiddenZoneRules.KnownToOpponent(handKnownAfter),
            "the identity-marked hand card stays in its true slot with its mark");
        foreach (IPlayable gizmo in deck.Where(c => c.Card.Id == "CAP_400t2t").ToList())
        {
            int after = IndexOf(deck, gizmo.Id);
            Check(HiddenZoneRules.KnownToOpponent(gizmo), "the identity mark travels with the gizmo");
            Check(after >= 0 && deckOrder[after] == gizmoIndexBefore[gizmo.Id],
                $"the gizmo {gizmo.Id} sits at the slot the sample dealt it to ({gizmoIndexBefore[gizmo.Id]} -> {after})");
            Check(gizmo.Card.Id == "CAP_400t2t", "the gizmo's card is untouched");
        }

        // 位置标记的牌库牌还在那一张。
        Check(IndexOf(deck, deckPositioned.Id) == positionIndexBefore,
            "the position-marked deck card stays at its index");
        Check(HiddenZoneRules.PositionKnownToOpponent(deckPositioned), "the position mark survives the install");
        Check(deckPositioned.Card.AssetId == Cards.FromId("CS2_168").AssetId, "the position-marked card is untouched");

        // 残差槽是真牌。
        foreach (int id in residualIds)
            Check(deck.First(c => c.Id == id).Card.AssetId == Cards.FromId("CS2_168").AssetId,
                $"the residual slot of entity {id} keeps the true card");

        // 静默重排：不重开 DECK 触发器、不改 OrderOfPlay。重排合法地调换区里的次序，OOP 的不变量
        // 按实体比（各实体的 OOP 没变），次序敏感的序列先按实体号排一遍。
        IPlayable jailAfter = deck.First(c => c.Card.Id == "JAIL_974");
        Check(ReferenceEquals(jailAfter.ActivatedTrigger, jailTriggerBefore),
            "the silent reorder does not re-open the DECK trigger");
        Check(jailAfter[GameTag.TAG_SCRIPT_DATA_NUM_1] == jailProgressBefore,
            "the DECK trigger did not re-fire (no death counted without a death)");
        Check(deck.Concat<IPlayable>(secret).Select(e => (e.Id, e.OrderOfPlay)).OrderBy(pair => pair.Id)
                .SequenceEqual(oopBefore.OrderBy(pair => pair.Id)),
            "the silent reorder leaves every OrderOfPlay unchanged");

        // 根方三个区逐张没动；根方观察编码装前装后一字不差。
        Check(ZoneList(root.HandZone).SequenceEqual(rootHand) && ZoneList(root.DeckZone).SequenceEqual(rootDeck)
            && ZoneList(root.SecretZone).SequenceEqual(rootSecret),
            "the root player's hand, deck and secrets are untouched");
        Check(Observation.Build(game, root, root.Options()).Bytes().SequenceEqual(observationBefore),
            "the root player's observation encoding is byte-identical after the install");
    }

    // 核对失败抛 InvalidOperationException（Search 作废这一次模拟），而且抛在动手之前。
    private static void InstallThrowsOnBadSamples()
    {
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        Controller them = game.Player2;
        LeagueCardsProof.SetHand(game, them, "CS2_120", "CS2_168");
        Game world = game.CloneForSimulation(777);
        Controller cloneThem = world.Player2;

        // 槽数不对。
        var sample = Blank(cloneThem);
        sample.HandSlots = new Card[cloneThem.HandZone.Count + 1];
        ThrowsInstall(world, cloneThem, sample, "a hand slot array that is longer than the hand");

        // 重排不是排列（全 0）。
        sample = Blank(cloneThem);
        sample.DeckOrder = new int[cloneThem.DeckZone.Count];
        ThrowsInstall(world, cloneThem, sample, "a deck order that is not a permutation");

        // 重排动了位置标记的牌。
        sample = Blank(cloneThem);
        HiddenZoneRules.SetPositionKnownToOpponent(cloneThem.DeckZone[1]);
        int[] order = Enumerable.Range(0, cloneThem.DeckZone.Count).ToArray();
        order[0] = 1;
        order[1] = 0;
        sample.DeckOrder = order;
        ThrowsInstall(world, cloneThem, sample, "a deck order that moves the position-marked card");

        // 残差槽被换。
        sample = Blank(cloneThem);
        sample.ResidualEntityIds = new[] { cloneThem.DeckZone[0].Id };
        sample.DeckSlots[0] = Cards.FromId("CS2_029");
        ThrowsInstall(world, cloneThem, sample, "a sample that redraws a residual slot");

        // 身份标记在的槽被换。
        sample = Blank(cloneThem);
        HiddenZoneRules.SetKnownToOpponent(cloneThem.HandZone[0]);
        sample.HandSlots[0] = Cards.FromId("CS2_029");
        ThrowsInstall(world, cloneThem, sample, "a sample that redraws an identity-marked slot");

        // 奥秘槽跨类型（SecretZone.ChangeEntity 只支持同类型）。
        game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        LeagueCardsProof.SetHand(game, game.Player1, "DMF_236");
        LeagueCardsProof.Play(game, "DMF_236");
        world = game.CloneForSimulation(778);
        cloneThem = world.Player1;
        sample = Blank(cloneThem);
        sample.SecretSlots[0] = Cards.FromId("CS2_168");
        ThrowsInstall(world, cloneThem, sample, "a secret slot that changes the type");
    }

    // 帮手本身就是静默的：不重开触发器、不改 OrderOfPlay、顺序真的换了（测试不空转）。
    private static void SilentReorderIsSilent()
    {
        List<Card> enemyDeck = Enumerable.Range(0, 30).Select(_ => Cards.FromId("CS2_168")).ToList();
        enemyDeck[12] = Cards.FromId("JAIL_974");
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), enemyDeck);
        DeckZone deck = game.Player2.DeckZone;
        IPlayable jail = deck.First(c => c.Card.Id == "JAIL_974");
        var jailTriggerBefore = jail.ActivatedTrigger;
        int jailProgressBefore = jail[GameTag.TAG_SCRIPT_DATA_NUM_1];
        var oopBefore = deck.Select(e => (e.Id, e.OrderOfPlay)).ToList();
        int firstBefore = deck[0].Id, secondBefore = deck[1].Id;

        int[] order = Enumerable.Range(0, deck.Count).ToArray();
        order[0] = 1;
        order[1] = 0;
        deck.ReorderSilently(order);

        Check(deck[0].Id == secondBefore && deck[1].Id == firstBefore, "the reorder actually swapped the first two cards");
        Check(ReferenceEquals(deck.First(c => c.Card.Id == "JAIL_974").ActivatedTrigger, jailTriggerBefore),
            "ReorderSilently does not re-open the DECK trigger");
        Check(deck.First(c => c.Card.Id == "JAIL_974")[GameTag.TAG_SCRIPT_DATA_NUM_1] == jailProgressBefore,
            "ReorderSilently does not re-fire the DECK trigger (no progress without a death)");
        // 重排调换的是区里的次序；OOP 的不变量按实体比（各实体的 OOP 没变）。
        Check(deck.Select(e => (e.Id, e.OrderOfPlay)).OrderBy(pair => pair.Id).SequenceEqual(oopBefore.OrderBy(pair => pair.Id)),
            "ReorderSilently leaves every OrderOfPlay unchanged");
    }

    // 效果变形把来路换成变形的（OnTransformed：Fixed 写死的新定义，标记按 R1 重判——先清掉），
    // Install 的换装不换（_installing 置位，OnTransformed 跳过）。
    private static void TransformVsInstallProvenance()
    {
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        Controller them = game.Player2;
        LeagueCardsProof.SetHand(game, them, "CS2_168");
        IPlayable card = them.HandZone[0];
        HiddenZoneRules.SetProvenance(card, new Provenance(ProvenanceKind.Discover, 42, 0, 0));
        HiddenZoneRules.SetKnownToOpponent(card);
        Generic.ChangeEntity(them, card, Cards.FromId("CS2_120"), removeEnchantments: false);   // 效果变形走的就是这一条
        IPlayable transformed = them.HandZone[0];
        Check(transformed.Card.Id == "CS2_120", "the hand minion is transformed in place");
        Provenance after = HiddenZoneRules.ProvenanceOf(transformed);
        Check(after.Kind == ProvenanceKind.Fixed && after.P1 == Cards.FromId("CS2_120").AssetId,
            $"an effect transform re-stamps the provenance as Fixed of the new definition ({after.Kind}/{after.P1})");
        Check(!HiddenZoneRules.KnownToOpponent(transformed),
            "an effect transform re-judges the identity mark (cleared until the effect re-sets it)");

        // Install 的换装不换：来路留在真槽的记录上（世界里这张牌就是从这个池抽出来的）。
        Game world = game.CloneForSimulation(5150);
        Controller cloneThem = world.Player2;
        var sample = Blank(cloneThem);
        sample.HandSlots[0] = Cards.FromId("CS2_029");
        Provenance beforeInstall = HiddenZoneRules.ProvenanceOf(cloneThem.HandZone[0]);
        Check(beforeInstall.Kind == ProvenanceKind.Fixed, "the clone carries the transformed provenance");
        HiddenZoneRules.Install(world, cloneThem, sample);
        Provenance afterInstall = HiddenZoneRules.ProvenanceOf(cloneThem.HandZone[0]);
        Check(afterInstall.Kind == beforeInstall.Kind && afterInstall.P1 == beforeInstall.P1,
            "Install's relabel keeps the provenance (_installing skips OnTransformed)");
        Check(cloneThem.HandZone[0].Card.Id == "CS2_029", "the hand slot holds the sampled card");
    }

    // R3 的分岔：手牌原地换、带状态（removeEnchantments: false）——新牌接手这个槽的费用修饰；
    // 牌库和奥秘的位置要随机排，换牌不带槽位状态（true）。费用修饰打在副本的实体上（R3 管的是换装路径）。
    private static void CostModificationFollowsTheSlot()
    {
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        Controller them = game.Player2;
        LeagueCardsProof.SetHand(game, them, "CS2_120");
        Game world = game.CloneForSimulation(424242);
        Controller cloneThem = world.Player2;
        IPlayable handCard = cloneThem.HandZone[0];
        IPlayable deckCard = cloneThem.DeckZone[cloneThem.DeckZone.Count - 1];
        CostRules.AddModifier((Playable)handCard, EffectOperator.SUB, 1);
        CostRules.AddModifier((Playable)deckCard, EffectOperator.SUB, 1);
        Check(handCard.Cost == 1, $"the reduced hand card costs 1 ({handCard.Cost})");
        Check(deckCard.Cost == 0, $"the reduced deck card costs 0 ({deckCard.Cost})");

        var sample = Blank(cloneThem);
        int deckIndex = cloneThem.DeckZone.Count - 1;
        sample.HandSlots[0] = Cards.FromId("CS2_168");        // 1 费：修饰接手的话 0，丢了就是 1
        sample.DeckSlots[deckIndex] = Cards.FromId("CS2_120"); // 2 费：丢了就是 2，接手的话 1
        HiddenZoneRules.Install(world, cloneThem, sample);
        Check(cloneThem.HandZone[0].Cost == 0,
            $"the relabelled hand card takes over the slot's cost modification (cost {cloneThem.HandZone[0].Cost}, expected 0)");
        Check(cloneThem.DeckZone[deckIndex].Cost == 2,
            $"the relabelled deck card drops the slot's cost modification (cost {cloneThem.DeckZone[deckIndex].Cost}, expected 2)");
    }

    // 装填期的进手钩子豁免与 OOP 保留（2026-12-24 采样故障族修复）：换装经过 Generic.ChangeEntity 的手牌尾部，
    // 泰坦考据学家欧斯克的 Roll、教派分歧的分裂、手牌进度在真实对局里照跑，在 Install 里整块跳过——否则
    // 换上的定义当场被 Roll 改走、分裂插卡错位槽账，装填校验必炸。牌库换装的跨类型路径造新实体，
    // OrderOfPlay 是新构造的 0——牌库实体可带非零 OOP（进过场再回牌库），新实体要跟身份带走。
    private static void InstallSkipsHandEntryHooksAndCarriesOrderOfPlay()
    {
        // 闸门不空转：真实对局里一张手牌被效果变成教派分歧，进手钩子按新定义触发（母卡退役、半卡进手）。
        Game game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        Controller them = game.Player2;
        LeagueCardsProof.SetHand(game, them, "CS2_168", "CS2_168");
        int countBefore = them.HandZone.Count;
        Generic.ChangeEntity(them, them.HandZone[0], Cards.FromId("CATA_306"), removeEnchantments: false);
        Check(them.HandZone.Count != countBefore
                || them.HandZone.Any(c => c.Card.Id.StartsWith("CATA_306t")),
            "outside an install the hand-entry hooks still fire (a change into the Schism splits in the hand)");

        // Install 的换装整块跳过：换走的欧斯克（旧实体的 Roll 不跑）、换来的教派分歧（新定义的分裂不跑）。
        game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        them = game.Player2;
        LeagueCardsProof.SetHand(game, them, "TLC_452", "CS2_168", "CS2_168");
        Game world = game.CloneForSimulation(60606);
        Controller cloneThem = world.Player2;
        var sample = Blank(cloneThem);
        sample.HandSlots[0] = Cards.FromId("CS2_029");   // 欧斯克 → 法术：旧实体的 HandEntryTask 不跑
        sample.HandSlots[1] = Cards.FromId("CATA_306");  // 法术位换到教派分歧：新定义的分裂不跑（不插半卡）
        HiddenZoneRules.Install(world, cloneThem, sample);
        Check(cloneThem.HandZone.Count == 3,
            "the install leaves the hand size alone (no roll, no split)");
        Check(cloneThem.HandZone[0].Card.Id == "CS2_029",
            "the slot that held the Osk holds the sampled card (the roll did not re-relabel it)");
        Check(cloneThem.HandZone[1].Card.Id == "CATA_306",
            "the slot sampled to the Schism holds it un-split (no half-card inserted)");
        Check(cloneThem.HandZone[2].Card.Id == "CS2_168", "the untouched hand slot keeps the true card");

        // 牌库跨类型换装走新实体：OrderOfPlay 跟身份走（新构造是 0，装填的按实体号对账会当场炸）。
        game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30));
        them = game.Player2;
        world = game.CloneForSimulation(60607);
        cloneThem = world.Player2;
        IPlayable deckMinion = cloneThem.DeckZone[0];
        deckMinion.OrderOfPlay = 37;    // 「进过场再回牌库」留下的非零 OOP，直接钉在实体上（不变量是跟身份走）
        var deckSample = Blank(cloneThem);
        deckSample.DeckSlots[0] = Cards.FromId("CS2_029");   // 随从→法术：走新实体路径
        HiddenZoneRules.Install(world, cloneThem, deckSample);
        Check(cloneThem.DeckZone.Any(c => c.Id == deckMinion.Id && c.Card.Id == "CS2_029"),
            "the cross-type deck relabel succeeds");
        Check(cloneThem.DeckZone.First(c => c.Id == deckMinion.Id).OrderOfPlay == 37,
            "the fresh entity carries the deck card's OrderOfPlay (37, not the fresh 0)");
    }
}
