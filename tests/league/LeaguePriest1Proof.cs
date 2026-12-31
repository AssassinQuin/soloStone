using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 牧师（第 1 批）16 张卡的行为（清单 batch-09）。登记在 Sets/League/LeagueCards.cs。
// 任务线寻求指引（SW_433）没有写：引擎按 QUEST 标签装任务，卡表给任务线的是 QUESTLINE 标签，
// 它的四个衍生牌也不在卡表里，要引擎先支持任务线。
// 对局里双方都是牧师英雄（HERO_09），英雄技能费用 2。测试牌都取自基础卡表：
//   随从：CS2_168 鱼人袭击者（1 费 2/1）  CS2_172 血沼迅猛龙（2 费 3/2）  CS2_120 沼泽爬行者（2 费 2/3）
//         CS2_121 冰霜狼步兵（2 费 2/2 嘲讽）  CS2_179 森金持盾卫士（4 费 3/5 嘲讽）  CS2_182 雪人（4 费 4/5）
//         CS2_186 战争傀儡（7 费 7/7）  CS2_200 石拳食人魔（6 费 6/7）  EX1_008 白银侍从（1 费 1/1 圣盾）
//         CS2_142 狗头人地卜师（2 费 2/2，法术伤害 +1）
//   法术：CS2_029 火球术（4 费火焰，6 点伤害）  CS2_024 冰霜箭（2 费冰霜）  CS2_023 奥术智慧（3 费奥术，抽 2 张）
//         CS2_063 堕落（1 费暗影）  CS2_003 心灵视界（1 费暗影）  CS2_004 真言术：盾（1 费，+2 生命，抽 1 张）
//         CFM_630 伪造的幸运币（0 费，本回合得 1 个法力水晶）
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeaguePriest1Proof
{
    // 这一批写了行为的 16 张卡（卡牌 ID）。
    private static readonly string[] BatchCards = {
        "SCH_514", "DEEP_026", "NX2_019", "SW_446", "SW_448", "TOY_381", "VAC_419", "SW_012",
        "SW_444", "JAM_022", "TSC_210", "DEEP_025", "SW_441", "LEG_CS3_028", "VAC_457", "ETC_335"
    };

    private const int SmokeSeeds = 20;   // 冒烟局的局数：种子 1..SmokeSeeds，先手轮流

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-priest-1")]
    internal static void Run()
    {
        RaiseDead();
        PendantOfEarth();
        MindSear();
        VoidtouchedAttendant();
        DarkbishopBenedictus();
        PapercraftAngel();
        Acupuncture();
        ShadowclothNeedle();
        TwilightDeceptor();
        Deafen();
        Illuminate();
        ShatteredReflections();
        ShardOfTheNaaru();
        ThriveInTheShadows();
        RestInPeace();
        LoveEverlasting();
        Snapshots();
        Smoke();
        Console.WriteLine("PASS league priest 1: Raise Dead needs a friendly death and returns up to two fresh copies after 3 damage to the hero;"
            + " Pendant of Earth discovers among the deck's minions and heals for the drawn minion's Cost;"
            + " Mind Sear deals 2 to a minion and 3 to the enemy hero only when it dies, both boosted by Spell Damage;"
            + " Voidtouched Attendant adds 1 to every hit on both heroes and to nothing else;"
            + " Darkbishop Benedictus enters Shadowform at the start of the game when the deck holds no non-Shadow spell;"
            + " Papercraft Angel makes the Hero Power cost 0 while it is on the board; Acupuncture deals 4 to both heroes;"
            + " Shadowcloth Needle deals 1 to all enemies and loses a durability after each own Shadow spell, and three casts use it up;"
            + " Twilight Deceptor draws a Shadow spell only when a hero took damage this turn; Deafen silences, and with Combo also deals 2;"
            + " Illuminate dredges and takes 3 off the chosen spell's Cost; Shattered Reflections puts a copy of the minion into hand, deck and battlefield;"
            + " Shard of the Naaru silences the enemy minions only and trades for 1 mana; Thrive in the Shadows discovers among the deck's spells;"
            + " Rest in Peace summons each player's highest Cost minion that died; Love Everlasting takes 2 off the first spell of each turn"
            + " and ends after a turn without a spell; the pending choices survive a snapshot round-trip;"
            + " and the batch's cards finish greedy smoke games with every card played");
    }

    // ---- 帮助函数 ----

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static string[] BoardIds(Controller player) => player.BoardZone.Select(m => m.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    private static int Cost(Controller player, string id) => InHand(player, id).Cost;

    private static string Join(IEnumerable<string> ids) => string.Join(",", ids);

    // 这一批的对局：固定种子、不洗牌、狂野联赛、跳过换牌，开到一号玩家第一回合的行动阶段；双方都是牧师英雄。
    // 牌表默认各是 10 张 CS2_168。写法照 LeagueCardsProof.NewGame（那里不能选英雄职业，这里要查英雄技能的费用）。
    private static Game NewGame(IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null)
    {
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.PRIEST,
            Player1Deck = (deck1 ?? deck).ToList(), Player2Deck = (deck2 ?? deck).ToList() });
        game.StartGame();
        return game;
    }

    // 牌表按 idsTopDown 给（第一张最先被发走，最后一张在牌库底）。
    private static IEnumerable<Card> DeckOf(params string[] idsTopDown) => idsTopDown.Select(Cards.FromId);

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    // 和埃尔文野猪的 proof 一样：标 ToBeDestroyed，走完整的死亡结算。
    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static void SetHand(Game game, Controller player, params string[] ids) => LeagueCardsProof.SetHand(game, player, ids);

    // 牌库只剩 idsTopDown（第一张在牌库顶）：原来的牌挪到搁置区，再从下往上放进去。
    private static void DeckOfOnly(Controller player, params string[] idsTopDown)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        for (int i = idsTopDown.Length - 1; i >= 0; i--)
            Entity.FromCard(player, Cards.FromId(idsTopDown[i]), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标。法力顶满（照 LeagueCardsProof.Play）。
    private static void Play(Controller player, string id, int target = -1)
    {
        var source = player.HandZone.First(c => c.Card.Id == id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(player.Game.Process(task), "legal play rejected: " + id);
    }

    private static bool CanPlay(Controller player, string id) =>
        player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == id);

    private static void EndTurn(Game game)
    {
        var player = game.CurrentPlayer;
        Check(game.Process(EndTurnTask.Any(player)), "ending the turn is accepted");
        Check(game.CurrentPlayer != player, "the turn passed to the other player");
    }

    // 挂起的选择（发现、探底）里各选项绑着的原实体，照选项顺序。选项是搁置区里的展示实体，用 BoundEntity 指回牌库里的那张。
    private static IPlayable[] Offered(Controller player) => player.Choice.Choices
        .Select(id => player.Game.IdEntityDic[player.Game.IdEntityDic[id][DiscoverRealRules.BoundEntity]]).ToArray();

    private static string[] OfferedIds(Controller player) => Offered(player).Select(p => p.Card.Id).ToArray();

    // 回答挂起的选择：这类选择（引擎的 DecisionSpellTask）挂着一个待续的效果，Game.Process 一律拒绝，
    // 只走得通引擎的 TryAnswer，模拟器的 Runner.Act 也是这条路。先从 Options() 的 ChooseTask 里挑绑在 real 上的那个选项。
    private static void Answer(Controller player, IPlayable real)
    {
        var game = player.Game;
        Check(player.Choice != null && player.Choice.ChoiceType == ChoiceType.GENERAL, "a general choice is pending");
        var task = player.Options().OfType<ChooseTask>()
            .SingleOrDefault(t => t.Choices.Count == 1 && game.IdEntityDic[t.Choices[0]][DiscoverRealRules.BoundEntity] == real.Id);
        Check(task != null, "the pending choice offers the expected card as a ChooseTask in Options()");
        var pending = game.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
        // 发现类选择走引擎的挂起效果（DecisionSpellTask），在 GetPendingDecisions 里是 SuspendedEffect；
        // 液压压裂那种直接在现有实体里选的（LeagueChoices）才是 GeneralChoice。
        Check(pending.Kind == DecisionKind.SuspendedEffect && pending.Options.Any(o => o.EntityId == task.Choices[0]),
            "GetPendingDecisions shows the same suspended choice for the same controller");
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, player.Id, task.Choices), out var error), "answering through TryAnswer is accepted: " + error);
    }

    private static int PowerCost(Controller player) => player.Hero.HeroPower.Cost;

    private static int LoveCount(Controller player) =>
        player.AppliedEnchantments?.Count(e => e.Card.Id == "ETC_335e") ?? 0;

    // 这张法术在 Options() 里的打出方式：至少一种，目标都是随从。
    private static void TargetsMinionsOnly(Controller player, string id)
    {
        var tasks = player.Options().OfType<PlayCardTask>().Where(t => t.Source?.Card.Id == id).ToArray();
        Check(tasks.Length > 0 && tasks.All(t => t.Target is Minion), id + " is offered with minion targets only: " + tasks.Length + " play(s)");
    }

    // ---- 逐张 ----

    // 亡者复生（SCH_514）：对你的英雄造成 3 点伤害。将两个在本局对战中死亡的友方随从移回你的手牌。
    private static void RaiseDead()
    {
        // 没有友方随从死过就打不出去；对面死过的不算。死过一只之后打得出去。
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "SCH_514");
        Check(!CanPlay(player, "SCH_514"), "Raise Dead is not playable before a friendly minion dies");
        Die(Summon(game.Player2, "CS2_168"));
        Check(!CanPlay(player, "SCH_514"), "Raise Dead is not playable when only an enemy minion died");
        Die(Summon(player, "CS2_168"));
        Check(CanPlay(player, "SCH_514"), "Raise Dead is playable after a friendly minion dies");

        // 死了一只：英雄掉 3 点，手牌多一张它的复本（带伤死的一样是白板）；复本是新实体，墓地里的那个不动。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SCH_514");
        var raptor = Summon(player, "CS2_172");
        raptor.Damage = 1;
        Die(raptor);
        int health = player.Hero.Health;
        Play(player, "SCH_514");
        Check(player.Hero.Health == health - 3, $"Raise Dead deals 3 to the hero: {player.Hero.Health}, was {health}");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_172" }), $"one dead minion comes back: [{Join(HandIds(player))}]");
        var back = (Minion)InHand(player, "CS2_172");
        Check(back.Id != raptor.Id && back.AttackDamage == 3 && back.Health == 2, "the returned card is a fresh base copy, a 3/2");
        Check(raptor.Zone.Type == Zone.GRAVEYARD, "the minion in the graveyard is left there");

        // 死了两只：按死亡的先后移回两张。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SCH_514");
        var first = Summon(player, "CS2_172");
        var second = Summon(player, "CS2_179");
        Die(first); Die(second);
        Play(player, "SCH_514");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_172", "CS2_179" }), $"both dead minions come back in death order: [{Join(HandIds(player))}]");

        // 死了三只：只移回两只，都是死过的那三只里的。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SCH_514");
        foreach (string id in new[] { "CS2_172", "CS2_179", "CS2_182" }) Die(Summon(player, id));
        Play(player, "SCH_514");
        Check(HandIds(player).Length == 2 && HandIds(player).All(id => id != "CS2_168"),
            $"three dead minions give two cards: [{Join(HandIds(player))}]");

        // 手牌 10 张（含它）：打出后手里 9 张，第一张复本放进去，第二张手牌已满、烧掉。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, Enumerable.Repeat("CS2_168", 9).Append("SCH_514").ToArray());
        Die(Summon(player, "CS2_172")); Die(Summon(player, "CS2_179"));
        Play(player, "SCH_514");
        Check(player.HandZone.Count == 10, $"a returned card fills the hand: {player.HandZone.Count}");
        int returned = player.HandZone.Count(c => c.Card.Id == "CS2_172" || c.Card.Id == "CS2_179");
        Check(returned == 1, $"only one of the two returned cards fits: {returned}");
        Check(player.GraveyardZone.Count(c => c.Card.Id == "CS2_172" || c.Card.Id == "CS2_179") == 3,
            "the dead minions and the burnt second copy are in the graveyard");

        // 英雄只剩 3 点血：那 3 点伤害打死自己，对局正常结束。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SCH_514");
        Die(Summon(player, "CS2_172"));
        player.Hero.Damage += player.Hero.Health - 3;
        Play(player, "SCH_514");
        Check(player.Hero.Health <= 0 && game.State == State.COMPLETE, $"the 3 damage kills a hero at 3: hero at {player.Hero.Health}, game {game.State}");
        Check(player.PlayState == PlayState.LOST && game.Player2.PlayState == PlayState.WON, "player 1 lost and player 2 won");
    }

    // 大地坠饰（DEEP_026）：从你的牌库中发现一张随从牌，为你的英雄恢复等同于其法力值消耗的生命值。
    private static void PendantOfEarth()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "DEEP_026", "DEEP_026", "DEEP_026");
        // 从上到下：冰霜箭（法术）、鱼人袭击者（1 费）、森金持盾卫士（4 费）、雪人（4 费）、火球术（法术）。
        DeckOfOnly(player, "CS2_024", "CS2_168", "CS2_179", "CS2_182", "CS2_029");
        player.Hero.Damage = 10;
        int deck = player.DeckZone.Count;
        Play(player, "DEEP_026");
        Check(player.Choice != null, "Pendant of Earth opens a choice");
        Check(OfferedIds(player).SequenceEqual(new[] { "CS2_182", "CS2_179", "CS2_168" }),
            $"the offers are the deck's minions, bottom to top, spells left out: [{Join(OfferedIds(player))}]");
        var murloc = Offered(player)[2];
        Answer(player, murloc);
        Check(player.Choice == null && player.HandZone.Count == 3 && player.HandZone.Any(c => c.Id == murloc.Id),
            $"the chosen minion itself is drawn from the deck: [{Join(HandIds(player))}]");
        Check(player.DeckZone.Count == deck - 1, $"the deck lost only the chosen card: {player.DeckZone.Count}, was {deck}");
        Check(player.Hero.Health == 21, $"the hero recovers the drawn minion's Cost, 1: {player.Hero.Health}");
        Play(player, "DEEP_026");
        Check(OfferedIds(player).SequenceEqual(new[] { "CS2_182", "CS2_179" }), "the drawn minion is no longer offered");
        Answer(player, Offered(player)[0]);
        Check(player.Hero.Health == 25 && player.HandZone.Last().Card.Id == "CS2_182", $"a 4 Cost minion heals 4: {player.Hero.Health}");
        player.Hero.Damage = 1;
        Play(player, "DEEP_026");
        Answer(player, Offered(player).Single());
        Check(player.Hero.Health == 30 && player.HandZone.Last().Card.Id == "CS2_179", $"healing stops at the maximum health: {player.Hero.Health}");

        // 牌库里没有随从：不开选择，也不回血。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "DEEP_026");
        DeckOfOnly(player, "CS2_024", "CS2_029");
        player.Hero.Damage = 10;
        Play(player, "DEEP_026");
        Check(player.Choice == null && player.HandZone.IsEmpty && player.DeckZone.Count == 2, "no minion in the deck: no choice, nothing drawn");
        Check(player.Hero.Health == 20, "no minion in the deck: no healing");

        // 同名的两张算一个选项：牌库里两张鱼人袭击者和一张森金，给两个选项；没选中的那张留在牌库里。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "DEEP_026");
        DeckOfOnly(player, "CS2_168", "CS2_168", "CS2_179");
        Play(player, "DEEP_026");
        Check(OfferedIds(player).SequenceEqual(new[] { "CS2_179", "CS2_168" }), $"two copies of one card are a single offer: [{Join(OfferedIds(player))}]");
        Answer(player, Offered(player)[1]);
        Check(player.DeckZone.Count(c => c.Card.Id == "CS2_168") == 1 && player.HandZone.Count == 1, "the other copy stays in the deck");
    }

    // 精神灼烧（NX2_019）：对一个随从造成 $2 点伤害。如果该随从死亡，则对敌方英雄造成 $3 点伤害。
    private static void MindSear()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "NX2_019", "NX2_019", "NX2_019", "NX2_019", "NX2_019");
        var enemy = game.Player2;
        var senjin = Summon(enemy, "CS2_179");
        TargetsMinionsOnly(player, "NX2_019");
        Play(player, "NX2_019", senjin.Id);
        Check(senjin.Health == 3 && senjin.Zone.Type == Zone.PLAY, $"Mind Sear deals 2 to the minion: {senjin.Health} health left");
        Check(enemy.Hero.Health == 30, "a minion that survives triggers nothing");

        var murloc = Summon(enemy, "CS2_168");
        Play(player, "NX2_019", murloc.Id);
        Check(murloc.Zone.Type == Zone.GRAVEYARD && enemy.Hero.Health == 27, $"a minion that dies costs the enemy hero 3: {enemy.Hero.Health}");

        // 法术伤害 +1：两段都加 1。7 点生命的随从打 3 点不死，英雄不掉血；3 点生命的随从打死，英雄掉 4 点。
        Summon(player, "CS2_142");
        var ogre = Summon(enemy, "CS2_200");
        Play(player, "NX2_019", ogre.Id);
        Check(ogre.Health == 4 && enemy.Hero.Health == 27, $"with Spell Damage +1 Mind Sear deals 3: {ogre.Health} health left, enemy hero {enemy.Hero.Health}");
        var croc = Summon(enemy, "CS2_120");
        Play(player, "NX2_019", croc.Id);
        Check(croc.Zone.Type == Zone.GRAVEYARD && enemy.Hero.Health == 23, $"the hit on the enemy hero is a spell hit too, 4: {enemy.Hero.Health}");

        // 自己的随从死了也是对敌方英雄造成伤害。
        var own = Summon(player, "CS2_168");
        Play(player, "NX2_019", own.Id);
        Check(own.Zone.Type == Zone.GRAVEYARD && enemy.Hero.Health == 19, $"a friendly minion dying still costs the enemy hero: {enemy.Hero.Health}");

        // 那一下把对面英雄打死：对局正常结束。
        game = NewGame();
        player = game.Player1;
        enemy = game.Player2;
        SetHand(game, player, "NX2_019");
        enemy.Hero.Damage += 27;
        murloc = Summon(enemy, "CS2_168");
        Play(player, "NX2_019", murloc.Id);
        Check(enemy.Hero.Health <= 0 && game.State == State.COMPLETE, $"the 3 damage kills a hero at 3: {enemy.Hero.Health}, game {game.State}");
        Check(player.PlayState == PlayState.WON && enemy.PlayState == PlayState.LOST, "player 1 won and player 2 lost");
    }

    // 虚触侍从（SW_446）：双方英雄受到的所有伤害提高一点。
    private static void VoidtouchedAttendant()
    {
        // 不在场：火球术 6 点。
        var game = NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        SetHand(game, player, "CS2_029", "CS2_029");
        Play(player, "CS2_029", enemy.Hero.Id);
        Play(player, "CS2_029", player.Hero.Id);
        Check(enemy.Hero.Health == 24 && player.Hero.Health == 24, $"without the attendant Fireball deals 6: {enemy.Hero.Health} and {player.Hero.Health}");

        // 在场：两个英雄各多掉 1 点；随从不加。
        game = NewGame();
        player = game.Player1;
        enemy = game.Player2;
        SetHand(game, player, "CS2_029", "CS2_029", "CS2_029");
        var attendant = Summon(player, "SW_446");
        Check(attendant.AttackDamage == 1 && attendant.Health == 3, "Voidtouched Attendant is a 1/3");
        Play(player, "CS2_029", enemy.Hero.Id);
        Play(player, "CS2_029", player.Hero.Id);
        Check(enemy.Hero.Health == 23 && player.Hero.Health == 23, $"with the attendant Fireball deals 7 to either hero: {enemy.Hero.Health} and {player.Hero.Health}");
        var ogre = Summon(enemy, "CS2_200");
        Play(player, "CS2_029", ogre.Id);
        Check(ogre.Health == 1 && ogre.Zone.Type == Zone.PLAY, $"minions take no extra damage: {ogre.Health} health left");

        // 被沉默（致聋术）之后不再加。
        SetHand(game, player, "CS2_029", "JAM_022");
        Play(player, "JAM_022", attendant.Id);
        Play(player, "CS2_029", enemy.Hero.Id);
        Check(attendant.IsSilenced && enemy.Hero.Health == 17, $"a silenced attendant adds nothing: enemy hero {enemy.Hero.Health}");

        // 离场之后不再加；法术伤害照常叠加。
        game = NewGame();
        player = game.Player1;
        enemy = game.Player2;
        SetHand(game, player, "CS2_029", "CS2_029", "CS2_029");
        attendant = Summon(player, "SW_446");
        Summon(player, "CS2_142");
        Play(player, "CS2_029", enemy.Hero.Id);
        Check(enemy.Hero.Health == 22, $"Spell Damage +1 and the attendant stack, 8 in all: {enemy.Hero.Health}");
        Die(attendant);
        Play(player, "CS2_029", enemy.Hero.Id);
        Check(enemy.Hero.Health == 15, $"after the attendant dies Fireball deals 7 again: {enemy.Hero.Health}");

        // 有护甲的英雄：先扣护甲 2，剩下的 4 点再加 1，英雄掉 5 点（和真实游戏一样：护甲掉 2、生命掉 5）。
        game = NewGame();
        player = game.Player1;
        enemy = game.Player2;
        SetHand(game, player, "CS2_029");
        Summon(player, "SW_446");
        enemy.Hero.Armor = 2;
        Play(player, "CS2_029", enemy.Hero.Id);
        Check(enemy.Hero.Armor == 0 && enemy.Hero.Health == 25, $"armor absorbs first, the rest gets +1: armor {enemy.Hero.Armor}, health {enemy.Hero.Health}");

        // 对面的英雄技能、随从打过来的伤害也一样加：对面用英雄技能打 1 点，实际掉 2 点。
        game = NewGame();
        player = game.Player1;
        enemy = game.Player2;
        SetHand(game, player, "SW_012", "CS2_179");
        Summon(player, "SW_446");
        Play(player, "CS2_179");
        Play(player, "SW_012");
        var defender = player.BoardZone.First(m => m.Card.Id == "CS2_179");
        EndTurn(game);
        Check(game.CurrentPlayer == enemy, "it is the opponent's turn");
        var attacker = Summon(enemy, "CS2_172");
        attacker.IsExhausted = false;   // 刚召唤的随从打不了，当作上一回合就在场上；这里要查的只是随从互撞不吃那 1 点。
        var attack = enemy.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id && t.Target?.Id == defender.Id);
        Check(attack != null, "the opponent's minion can attack");
        Check(game.Process(attack), "the attack is accepted");
        Check(defender.Health == 2, $"minion combat takes no extra damage: 5 health minus 3 attack, {defender.Health} left");
        Check(player.Hero.Health == 30 && enemy.Hero.Health == 30, "nobody else was hurt");
    }

    // 黑暗主教本尼迪塔斯（SW_448）：对战开始时：如果你的套牌中所有法术牌都是暗影法术牌，则进入暗影形态。
    private static void DarkbishopBenedictus()
    {
        const string shadowform = "EX1_625t";   // 暗影形态给的英雄技能：心灵尖刺
        // 牌表从上往下读，前四张进一号玩家的开场手牌（发 3 张、回合开始再抽 1 张）。
        // 它在开场手牌里、牌库里只剩暗影法术：进入暗影形态。
        var game = NewGame(DeckOf("CS2_063", "CS2_003", "CS2_168", "SW_448", "EX1_622", "CS2_168", "CS2_172", "CS2_182", "CS2_186", "CS2_120"));
        var player = game.Player1;
        Check(player.HandZone.Any(c => c.Card.Id == "SW_448") && player.DeckZone.All(c => c.Card.Type != CardType.SPELL || c.Card[GameTag.SPELL_SCHOOL] == 6),
            "the opening hand holds SW_448; the deck holds only Shadow spells");
        Check(player.Hero.HeroPower.Card.Id == shadowform, $"the hero power is Shadowform's: {player.Hero.HeroPower.Card.Id}");
        Check(PowerCost(player) == 2, $"Shadowform's hero power costs 2: {PowerCost(player)}");
        Check(game.Player2.Hero.HeroPower.Card.Id != shadowform, "the opponent, whose deck has no SW_448, keeps its Hero Power");

        // 牌库里有一张非暗影法术（冰霜箭）：不进入。
        game = NewGame(DeckOf("CS2_063", "CS2_003", "CS2_168", "SW_448", "CS2_024", "CS2_168", "CS2_172", "CS2_182", "CS2_186", "CS2_120"));
        player = game.Player1;
        Check(player.HandZone.Any(c => c.Card.Id == "SW_448") && player.DeckZone.Any(c => c.Card.Id == "CS2_024"), "SW_448 is in the opening hand and Frostbolt is in the deck");
        Check(player.Hero.HeroPower.Card.Id != shadowform, "a non-Shadow spell in the deck keeps the Hero Power");

        // 非暗影法术在开场手牌里、牌库里只剩暗影的：算「所有法术都是暗影」（看的是换牌之后的牌库）。
        game = NewGame(DeckOf("CS2_063", "CS2_024", "CS2_168", "SW_448", "EX1_622", "CS2_168", "CS2_172", "CS2_182", "CS2_186", "CS2_120"));
        player = game.Player1;
        Check(player.HandZone.Any(c => c.Card.Id == "CS2_024") && player.Hero.HeroPower.Card.Id == shadowform,
            "a non-Shadow spell in the opening hand does not stop Shadowform");

        // 牌库里一张法术都没有：也算「所有法术都是暗影」。
        game = NewGame(DeckOf("CS2_168", "CS2_172", "CS2_168", "SW_448", "CS2_182", "CS2_186", "CS2_120", "CS2_121"));
        Check(game.Player1.Hero.HeroPower.Card.Id == shadowform, "a deck without any spell enters Shadowform");

        // 对面牌库里有它、只有暗影法术：对面也进入；自己牌库里有非暗影法术的不进入。
        // 一号玩家发牌拿走前四张（冰霜箭放第五位，留在牌库里）；二号玩家发 4 张牌加硬币，前四张进手牌，
        // 牌库里剩 SW_448 和三张暗影法术。
        game = NewGame(DeckOf("CS2_168", "CS2_168", "CS2_168", "SW_448", "CS2_024", "CS2_168", "CS2_172", "CS2_182", "CS2_186", "CS2_120"),
            DeckOf("CS2_168", "CS2_168", "CS2_168", "CS2_168", "SW_448", "CS2_063", "CS2_003", "EX1_622"));
        Check(game.Player1.Hero.HeroPower.Card.Id != shadowform, "player 1, with Frostbolt left in the deck, keeps its Hero Power");
        Check(game.Player2.DeckZone.Any(c => c.Card.Id == "SW_448") && game.Player2.Hero.HeroPower.Card.Id == shadowform,
            "player 2 enters Shadowform for its own deck");

        // 牌表里没有这张牌就什么都不发生（上一局的一号玩家已经查过）；牌库里没有它、只有暗影法术也不进入。
        game = NewGame(DeckOf("CS2_063", "CS2_003", "CS2_168", "CS2_168", "EX1_622", "CS2_168", "CS2_172", "CS2_182", "CS2_186", "CS2_120"));
        Check(game.Player1.Hero.HeroPower.Card.Id != shadowform, "without SW_448 in the deck there is no Shadowform");
    }

    // 纸艺天使（TOY_381）：你的英雄技能的法力值消耗为（0）点。
    private static void PapercraftAngel()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "JAM_022");
        player.Hero.Damage = 5;
        Check(PowerCost(player) == 2, $"the priest Hero Power costs 2: {PowerCost(player)}");
        var angel = Summon(player, "TOY_381");
        Check(angel.AttackDamage == 2 && angel.Health == 3, "Papercraft Angel is a 2/3");
        Check(PowerCost(player) == 0, $"Papercraft Angel makes the Hero Power cost 0: {PowerCost(player)}");
        Check(PowerCost(game.Player2) == 2, $"the opponent's Hero Power still costs 2: {PowerCost(game.Player2)}");

        // 英雄技能照常能用：给英雄回 2 点生命，不花法力。
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var power = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == player.Hero.Id);
        Check(power != null, "the Hero Power can still be used");
        Check(game.Process(power), "using the Hero Power is accepted");
        Check(player.Hero.Health == 27 && player.RemainingMana == 10, $"the Hero Power restores 2 health for 0 mana: {player.Hero.Health} health, {player.RemainingMana} mana left");

        // 沉默、离场之后回到 2。
        Play(player, "JAM_022", angel.Id);
        Check(PowerCost(player) == 2, $"a silenced Papercraft Angel stops: the Hero Power costs {PowerCost(player)}");
        angel = Summon(player, "TOY_381");
        Check(PowerCost(player) == 0, "a second Papercraft Angel works the same way");
        Die(angel);
        Check(PowerCost(player) == 2, $"after it leaves the board the Hero Power costs {PowerCost(player)} again");
    }

    // 针灸（VAC_419）：对双方英雄造成 $4 点伤害。
    private static void Acupuncture()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "VAC_419", "VAC_419");
        var mine = Summon(player, "CS2_179");
        var theirs = Summon(game.Player2, "CS2_179");
        Play(player, "VAC_419");
        Check(player.Hero.Health == 26 && game.Player2.Hero.Health == 26, $"Acupuncture deals 4 to both heroes: {player.Hero.Health} and {game.Player2.Hero.Health}");
        Check(mine.Health == 5 && theirs.Health == 5, "minions are not touched");

        // 法术伤害 +1：两边都是 5 点。
        Summon(player, "CS2_142");
        Play(player, "VAC_419");
        Check(player.Hero.Health == 21 && game.Player2.Hero.Health == 21, $"Spell Damage +1 makes it 5 to both: {player.Hero.Health} and {game.Player2.Hero.Health}");
    }

    // 暗影布缝针（SW_012，0/3 武器）：在你施放一个暗影法术后，对所有敌人造成 1 点伤害。失去 1 点耐久度。
    private static void ShadowclothNeedle()
    {
        var game = NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        SetHand(game, player, "SW_012", "CS2_023", "CS2_063", "CS2_063", "CS2_003");
        var mine = Summon(player, "CS2_179");
        var croc1 = Summon(enemy, "CS2_120");
        var croc2 = Summon(enemy, "CS2_120");
        Play(player, "SW_012");
        var needle = player.Hero.Weapon;
        Check(needle != null && needle.Card.Id == "SW_012" && needle.AttackDamage == 0 && needle.Durability == 3, "Shadowcloth Needle is a 0/3 weapon");

        // 不是暗影的法术不触发。
        Play(player, "CS2_023");
        Check(enemy.Hero.Health == 30 && croc1.Health == 3 && croc2.Health == 3 && needle.Durability == 3, "a non-Shadow spell triggers nothing");

        // 每施放一个暗影法术：所有敌人 1 点，耐久掉 1；自己的随从不掉。
        Play(player, "CS2_063", croc1.Id);
        Check(enemy.Hero.Health == 29 && croc1.Health == 2 && croc2.Health == 2 && mine.Health == 5 && needle.Durability == 2,
            $"after one Shadow spell: enemy hero {enemy.Hero.Health}, enemy minions {croc1.Health}/{croc2.Health} health, durability {needle.Durability}");
        Play(player, "CS2_063", croc2.Id);
        Check(enemy.Hero.Health == 28 && croc1.Health == 1 && croc2.Health == 1 && needle.Durability == 1, "the second Shadow spell does it again");

        // 第三个：两个 2/1 死掉，耐久到 0，武器销毁。
        Play(player, "CS2_003");
        Check(croc1.Zone.Type == Zone.GRAVEYARD && croc2.Zone.Type == Zone.GRAVEYARD && enemy.Hero.Health == 27 && mine.Zone.Type == Zone.PLAY,
            $"the third Shadow spell kills the 1-health minions: enemy hero {enemy.Hero.Health}");
        Check(player.Hero.Weapon == null, "at 0 durability the needle is destroyed");

        // 对面施放暗影法术不触发。
        game = NewGame();
        player = game.Player1;
        enemy = game.Player2;
        SetHand(game, player, "SW_012");
        SetHand(game, enemy, "CS2_063");
        mine = Summon(player, "CS2_179");
        Play(player, "SW_012");
        EndTurn(game);
        Play(enemy, "CS2_063", mine.Id);
        Check(player.Hero.Health == 30 && mine.Health == 5 && player.Hero.Weapon?.Card.Id == "SW_012" && player.Hero.Weapon.Durability == 3,
            "the opponent casting a Shadow spell triggers nothing");

        // 这 1 点来自武器、不是法术，也不吃法术伤害。
        game = NewGame();
        player = game.Player1;
        enemy = game.Player2;
        SetHand(game, player, "SW_012", "CS2_063");
        Summon(player, "CS2_142");
        croc1 = Summon(enemy, "CS2_120");
        Play(player, "SW_012");
        Play(player, "CS2_063", croc1.Id);
        Check(enemy.Hero.Health == 29 && croc1.Health == 2, $"Spell Damage +1 does not raise the needle's damage: {enemy.Hero.Health}, {croc1.Health} health left");
    }

    // 暮光欺诈者（SW_444）：战吼：如果有英雄在本回合中受到伤害，抽一张暗影法术牌。
    private static void TwilightDeceptor()
    {
        // 本回合没有英雄受过伤：不抽。
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "SW_444");
        // 从上到下：鱼人袭击者、堕落（暗影法术）、冰霜箭（非暗影法术）。
        DeckOfOnly(player, "CS2_168", "CS2_063", "CS2_024");
        int health = player.Hero.Health;
        Play(player, "SW_444");
        var deceptor = player.BoardZone.Single();
        Check(deceptor.Card.Id == "SW_444" && deceptor.AttackDamage == 2 && deceptor.Health == 3, "Twilight Deceptor is a 2/3");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 3, $"no hero took damage this turn: nothing is drawn, hand [{Join(HandIds(player))}]");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "and no fatigue");

        // 只有对面的英雄受过伤（火球术）：抽的是牌库里的暗影法术，不是牌库顶的那张。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SW_444", "CS2_029");
        DeckOfOnly(player, "CS2_168", "CS2_063", "CS2_024");
        Play(player, "CS2_029", game.Player2.Hero.Id);
        Play(player, "SW_444");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_063" }) && player.DeckZone.Count == 2,
            $"the enemy hero took damage: the Shadow spell is drawn, not the top card: [{Join(HandIds(player))}]");
        Check(player.DeckZone.TopCard.Card.Id == "CS2_168", "the cards above it stay in the deck");

        // 只有自己的英雄受过伤（亡者复生打自己 3 点）：也抽。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SW_444", "SCH_514");
        DeckOfOnly(player, "CS2_168", "CS2_063", "CS2_024");
        Die(Summon(player, "CS2_168"));
        Play(player, "SCH_514");
        Check(game.Player2.Hero.Health == 30, "only the own hero was hurt");
        Play(player, "SW_444");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_168", "CS2_063" }), $"the own hero taking damage is enough: [{Join(HandIds(player))}]");

        // 受伤是两个回合以前的事：不抽。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SW_444", "CS2_029");
        DeckOfOnly(player, "CS2_168", "CS2_063", "CS2_024", "CS2_172");
        Play(player, "CS2_029", game.Player2.Hero.Id);
        EndTurn(game);
        EndTurn(game);
        // 回合开始抽的那张（鱼人袭击者）也进了手牌，手里两张。
        Check(game.CurrentPlayer == player && player.HandZone.Count == 2 && player.HandZone.Any(c => c.Card.Id == "SW_444"),
            "a new turn for player 1, SW_444 still in hand next to the turn-start draw");
        Play(player, "SW_444");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_168" }) && player.DeckZone.Count == 3,
            "damage from an earlier turn does not count: only the turn-start draw is in the hand");

        // 牌库里没有暗影法术：什么都不抽，也不吃疲劳。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SW_444", "CS2_029");
        DeckOfOnly(player, "CS2_024", "CS2_029");
        Play(player, "CS2_029", game.Player2.Hero.Id);
        health = player.Hero.Health;
        Play(player, "SW_444");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2 && player.Hero.Health == health && player.Hero.Fatigue == 0,
            "no Shadow spell in the deck: nothing is drawn and fatigue is not triggered");
    }

    // 致聋术（JAM_022）：沉默一个随从。连击：并对其造成 $2 点伤害。
    private static void Deafen()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "JAM_022");
        var senjin = Summon(game.Player2, "CS2_179");
        TargetsMinionsOnly(player, "JAM_022");
        Play(player, "JAM_022", senjin.Id);
        Check(senjin.IsSilenced && !senjin.HasTaunt && senjin.Health == 5 && senjin.Zone.Type == Zone.PLAY,
            $"without Combo Deafen only silences: 3/5 without Taunt, {senjin.Health} health");

        // 连击（本回合先打出过一张牌，这里是 0 费的伪造的幸运币）：沉默，再造成 2 点伤害。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "CFM_630", "JAM_022", "JAM_022", "JAM_022", "JAM_022");
        senjin = Summon(game.Player2, "CS2_179");
        Play(player, "CFM_630");
        Play(player, "JAM_022", senjin.Id);
        Check(senjin.IsSilenced && !senjin.HasTaunt && senjin.Health == 3, $"with Combo Deafen silences and deals 2: 3/3 without Taunt, {senjin.Health} health");
        var yeti = Summon(game.Player2, "CS2_182");
        Play(player, "JAM_022", yeti.Id);
        Check(yeti.Health == 3 && yeti.Zone.Type == Zone.PLAY, "a 4/5 is left at 3 health");
        var murloc = Summon(game.Player2, "CS2_168");
        Play(player, "JAM_022", murloc.Id);
        Check(murloc.Zone.Type == Zone.GRAVEYARD, "a 2/1 dies");

        // 圣盾在沉默那一步就去掉了，吃得到后面的 2 点：1/1 的白银侍从被连击打死。
        var squire = Summon(game.Player2, "EX1_008");
        Check(squire.HasDivineShield, "Argent Squire starts with Divine Shield");
        Play(player, "JAM_022", squire.Id);
        Check(squire.Zone.Type == Zone.GRAVEYARD, "with Combo the Divine Shield is silenced away first, so the 2 damage kills the 1/1");

        // 连击那 2 点是法术伤害。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "CFM_630", "JAM_022");
        Summon(player, "CS2_142");
        var grunt = Summon(game.Player2, "CS2_121");
        Play(player, "CFM_630");
        Play(player, "JAM_022", grunt.Id);
        Check(grunt.Zone.Type == Zone.GRAVEYARD, "with Spell Damage +1 the Combo deals 3 and kills a 2/2");
    }

    // 金光闪耀（TSC_210）：探底。如果选中的是法术牌，使其法力值消耗减少（3）点。
    private static void Illuminate()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "TSC_210");
        // 从上到下：火球术（4 费）、森金持盾卫士（4 费）、鱼人袭击者（1 费）；牌库只有这三张。
        DeckOfOnly(player, "CS2_029", "CS2_179", "CS2_168");
        Play(player, "TSC_210");
        Check(player.Choice != null, "Illuminate opens the dredge choice");
        Check(OfferedIds(player).SequenceEqual(new[] { "CS2_168", "CS2_179", "CS2_029" }), $"the dredge offers the bottom three: [{Join(OfferedIds(player))}]");
        var fireball = Offered(player)[2];
        Check(fireball.Cost == 4, "the offered Fireball costs 4");
        Answer(player, fireball);
        Check(player.Choice == null && player.DeckZone.Count == 3 && player.DeckZone.TopCard.Id == fireball.Id,
            "the chosen spell is put on top of the deck; dredge only moves it");
        Check(fireball.Cost == 1, $"the chosen spell costs 3 less: {fireball.Cost}");
        Check(player.DeckZone.Select(c => c.Card.Id).SequenceEqual(new[] { "CS2_168", "CS2_179", "CS2_029" }), "from the bottom up: Murloc Raider, Sen'jin, Fireball");

        // 抽上来、打出去都是减过的费用。
        Generic.Draw(player);
        Check(player.HandZone.Count == 1 && player.HandZone.Single().Id == fireball.Id && Cost(player, "CS2_029") == 1, "drawing it keeps the reduced Cost");
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id && t.Target?.Id == game.Player2.Hero.Id);
        Check(game.Process(task) && player.UsedMana == 1 && game.Player2.Hero.Health == 24, $"playing it pays 1 mana for 6 damage: {player.UsedMana} mana, enemy hero {game.Player2.Hero.Health}");

        // 选中的是随从：放到牌库顶，费用不变。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "TSC_210");
        DeckOfOnly(player, "CS2_029", "CS2_179", "CS2_168");
        Play(player, "TSC_210");
        var senjin = Offered(player)[1];
        Answer(player, senjin);
        Check(player.DeckZone.TopCard.Id == senjin.Id && senjin.Cost == 4 && player.DeckZone.Count == 3, "a chosen minion goes on top with its Cost unchanged");

        // 减到 0 为止：3 费的奥术智慧变 0，2 费的冰霜箭也变 0。
        foreach (string id in new[] { "CS2_023", "CS2_024" })
        {
            game = NewGame();
            player = game.Player1;
            SetHand(game, player, "TSC_210");
            DeckOfOnly(player, "CS2_168", "CS2_179", id);
            Play(player, "TSC_210");
            var chosen = Offered(player).First(p => p.Card.Id == id);   // 探底从牌库最底下排起，选中的那张法术不一定在最后。
            Answer(player, chosen);
            Check(chosen.Cost == 0 && player.DeckZone.TopCard.Id == chosen.Id, $"{id}: the reduction stops at 0: {chosen.Cost}");
        }
    }

    // 破碎映像（DEEP_025）：选择一个随从，将一个它的复制置入你的手牌，牌库和战场。
    private static void ShatteredReflections()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "DEEP_025");
        int deck = player.DeckZone.Count;
        var yeti = Summon(player, "CS2_182");
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;   // DEEP_025 要 5 费，回合开始的 1 费用不起。
        TargetsMinionsOnly(player, "DEEP_025");
        Play(player, "DEEP_025", yeti.Id);
        Check(BoardIds(player).SequenceEqual(new[] { "CS2_182", "CS2_182" }), $"the battlefield holds the minion and its copy: [{Join(BoardIds(player))}]");
        var copy = player.BoardZone[1];
        Check(copy.Id != yeti.Id && copy.AttackDamage == 4 && copy.Health == 5, "the battlefield copy is a fresh 4/5");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_182" }), $"one copy is added to the hand: [{Join(HandIds(player))}]");
        Check(player.DeckZone.Count == deck + 1 && player.DeckZone.Count(c => c.Card.Id == "CS2_182") == 1, "one copy is shuffled into the deck");

        // 选敌方的随从：三个复本都是自己的。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "DEEP_025");
        deck = player.DeckZone.Count;
        var enemyYeti = Summon(game.Player2, "CS2_182");
        Play(player, "DEEP_025", enemyYeti.Id);
        Check(BoardIds(player).SequenceEqual(new[] { "CS2_182" }) && BoardIds(game.Player2).SequenceEqual(new[] { "CS2_182" }), "targeting an enemy minion summons the copy on the caster's side");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_182" }) && player.DeckZone.Count == deck + 1, "...and puts the other two copies into the caster's hand and deck");
        Check(game.Player2.HandZone.Count(c => c.Card.Id == "CS2_182") == 0, "the opponent gets nothing");

        // 战场满了：手牌和牌库里的复本照放，战场上的放不下。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "DEEP_025");
        deck = player.DeckZone.Count;
        for (int i = 0; i < 7; i++) Summon(player, "CS2_168");
        enemyYeti = Summon(game.Player2, "CS2_182");
        Play(player, "DEEP_025", enemyYeti.Id);
        Check(player.BoardZone.Count == 7 && player.BoardZone.All(m => m.Card.Id == "CS2_168"), "a full battlefield gets no copy");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_182" }) && player.DeckZone.Count == deck + 1, "the hand and deck copies are still added");

        // 带着附魔的目标：战场上的复本带着附魔，手牌里的复本是白板。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "DEEP_025", "CS2_004");
        yeti = Summon(player, "CS2_182");
        Play(player, "CS2_004", yeti.Id);
        Check(yeti.Health == 7, "Power Word: Shield takes the Yeti to 4/7");
        Play(player, "DEEP_025", yeti.Id);
        copy = player.BoardZone[1];
        var inHand = (Minion)player.HandZone.First(c => c.Card.Id == "CS2_182");
        Check(copy.AttackDamage == 4 && copy.Health == 7, $"the battlefield copy keeps the enchantments: {copy.AttackDamage}/{copy.Health}");
        Check(inHand.AttackDamage == 4 && inHand.Health == 5, $"the hand copy is the base card: {inHand.AttackDamage}/{inHand.Health}");
    }

    // 纳鲁碎片（SW_441）：可交易。沉默所有敌方随从。
    private static void ShardOfTheNaaru()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "SW_441");
        var mine = Summon(player, "CS2_121");
        var grunt = Summon(game.Player2, "CS2_121");
        var senjin = Summon(game.Player2, "CS2_179");
        Play(player, "SW_441");
        Check(grunt.IsSilenced && !grunt.HasTaunt && grunt.Zone.Type == Zone.PLAY && senjin.IsSilenced && !senjin.HasTaunt,
            "all enemy minions are silenced and stay on the battlefield");
        Check(!mine.IsSilenced && mine.HasTaunt, "friendly minions are untouched");

        // 可交易：花 1 点法力把它洗回牌库、抽一张牌；不结算它的效果。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "SW_441");
        grunt = Summon(game.Player2, "CS2_121");
        int deck = player.DeckZone.Count, hand = player.HandZone.Count;
        var top = player.DeckZone.TopCard;
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var trade = player.Options().SingleOrDefault(t => t.PlayerTaskType == PlayerTaskType.TRADE_CARD && t.Source?.Card.Id == "SW_441");
        Check(trade != null, "Shard of the Naaru can be traded");
        Check(game.Process(trade), "the trade is accepted");
        Check(player.HandZone.Count == hand && player.HandZone.Any(c => c.Id == top.Id) && player.HandZone.All(c => c.Card.Id != "SW_441"),
            $"trading draws a card and gives up the spell: [{Join(HandIds(player))}]");
        Check(player.DeckZone.Count == deck && player.DeckZone.Count(c => c.Card.Id == "SW_441") == 1, "the traded spell is back in the deck");
        Check(player.UsedMana == 1, $"trading costs 1 mana: {player.UsedMana}");
        Check(grunt.HasTaunt, "trading does not cast the spell");
    }

    // 暗中生长（LEG_CS3_028）：从你的牌库中发现一张法术牌。
    private static void ThriveInTheShadows()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "LEG_CS3_028");
        // 从上到下：鱼人袭击者（随从）、奥术智慧（3 费）、火球术（4 费）、冰霜箭（2 费）。
        DeckOfOnly(player, "CS2_168", "CS2_023", "CS2_029", "CS2_024");
        int deck = player.DeckZone.Count;
        Play(player, "LEG_CS3_028");
        Check(player.Choice != null, "Thrive in the Shadows opens a choice");
        Check(OfferedIds(player).SequenceEqual(new[] { "CS2_024", "CS2_029", "CS2_023" }), $"the offers are the deck's spells, bottom to top: [{Join(OfferedIds(player))}]");
        var fireball = Offered(player)[1];
        Answer(player, fireball);
        Check(player.Choice == null && player.HandZone.Count == 1 && player.HandZone.Single().Id == fireball.Id && fireball.Cost == 4,
            "the chosen spell itself is drawn, at its own Cost");
        Check(player.DeckZone.Count == deck - 1 && player.DeckZone.Count(c => c.Card.Id == "CS2_168") == 1, "the rest of the deck, the minion included, stays");

        // 牌库里没有法术：不开选择，什么都不发生。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "LEG_CS3_028");
        DeckOfOnly(player, "CS2_168", "CS2_179");
        Play(player, "LEG_CS3_028");
        Check(player.Choice == null && player.HandZone.IsEmpty && player.DeckZone.Count == 2 && player.Hero.Fatigue == 0,
            "no spell in the deck: no choice, nothing drawn, no fatigue");
    }

    // 安息（VAC_457）：每个玩家分别召唤其在本局对战中死亡的法力值消耗最高的随从。
    private static void RestInPeace()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "VAC_457");
        Die(Summon(player, "CS2_168"));
        var senjin = Summon(player, "CS2_179");
        senjin.Damage = 2;
        Die(senjin);
        Die(Summon(game.Player2, "CS2_182"));
        Die(Summon(game.Player2, "CS2_186"));
        Play(player, "VAC_457");
        Check(BoardIds(player).SequenceEqual(new[] { "CS2_179" }), $"the caster gets its highest Cost minion that died, CS2_179 (4) over CS2_168 (1): [{Join(BoardIds(player))}]");
        var raised = player.BoardZone.Single();
        Check(raised.AttackDamage == 3 && raised.Health == 5, "summoned fresh, at full health");
        Check(BoardIds(game.Player2).SequenceEqual(new[] { "CS2_186" }) && game.Player2.BoardZone.Single().AttackDamage == 7,
            $"the opponent gets its own highest, CS2_186 (7) over CS2_182 (4): [{Join(BoardIds(game.Player2))}]");

        // 最高费用并列：在并列的那些里随机挑一个死亡事件，只召唤一个。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "VAC_457");
        Die(Summon(player, "CS2_168"));
        Die(Summon(player, "CS2_179"));
        Die(Summon(player, "CS2_182"));
        Play(player, "VAC_457");
        Check(player.BoardZone.Count == 1 && (BoardIds(player)[0] == "CS2_179" || BoardIds(player)[0] == "CS2_182"),
            $"a tie at the highest Cost summons one of the tied minions: [{Join(BoardIds(player))}]");

        // 一边没死过随从就不召唤；战场满的那一边也不召唤。
        game = NewGame();
        player = game.Player1;
        SetHand(game, player, "VAC_457");
        Die(Summon(game.Player2, "CS2_186"));
        for (int i = 0; i < 7; i++) Summon(game.Player2, "CS2_168");
        Play(player, "VAC_457");
        Check(player.BoardZone.IsEmpty, "a player without a dead minion summons nothing");
        Check(game.Player2.BoardZone.Count == 7 && game.Player2.BoardZone.All(m => m.Card.Id == "CS2_168"), "a full battlefield gets no summon");
    }

    // 真爱永恒（ETC_335）：你每个回合使用的第一张法术牌的法力值消耗减少（2）点。此效果持续到你在你的回合中未使用法术牌为止。
    private static void LoveEverlasting()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "ETC_335", "ETC_335", "CS2_029", "CS2_023", "CS2_172");
        SetHand(game, game.Player2, "CFM_630");
        Check(Cost(player, "CS2_029") == 4 && Cost(player, "CS2_023") == 3 && Cost(player, "CS2_172") == 2, "before: Fireball 4, Arcane Intellect 3, Bloodfen Raptor 2");

        // 打出它的那个回合，第一张法术是它自己：别的法术不减费。
        Play(player, "ETC_335");
        Check(LoveCount(player) == 1, "casting Love Everlasting attaches its enchantment");
        Check(Cost(player, "CS2_029") == 4 && Cost(player, "CS2_023") == 3, "on the turn it is cast the first spell was Love Everlasting itself: no discount");
        Play(player, "ETC_335");
        Check(LoveCount(player) == 1, "a second Love Everlasting does not stack");

        // 这个回合用过法术：回合结束时还在。对面施放法术不算自己的。
        EndTurn(game);
        Check(LoveCount(player) == 1, "a turn with a spell played keeps Love Everlasting");
        Check(Cost(player, "CS2_029") == 4 && Cost(player, "CS2_023") == 3,
            "the opponent's turn does not discount the controller's hand");
        Play(game.Player2, "CFM_630");
        EndTurn(game);
        Check(LoveCount(player) == 1, "the opponent's spell does not end Love Everlasting");

        // 下一个回合：第一张法术减 2，随从不减；用过之后这个回合不再减。
        Check(Cost(player, "CS2_029") == 2 && Cost(player, "CS2_023") == 1 && Cost(player, "CS2_172") == 2,
            $"next turn the first spell costs 2 less; minions are unaffected: {Cost(player, "CS2_029")}, {Cost(player, "CS2_023")}, {Cost(player, "CS2_172")}");
        Play(player, "CS2_029", game.Player2.Hero.Id);
        Check(player.UsedMana == 2 && game.Player2.Hero.Health == 24, $"Fireball is played for 2 mana and deals 6: {player.UsedMana} mana, enemy hero {game.Player2.Hero.Health}");
        Check(Cost(player, "CS2_023") == 3, "the discount is used up for this turn");
        EndTurn(game);
        Check(LoveCount(player) == 1, "a turn with a spell played keeps Love Everlasting");
        EndTurn(game);

        // 再下一个回合又减；这个回合一张法术都不出，回合结束时摘掉，以后不再有。
        Check(Cost(player, "CS2_023") == 1, $"a new turn: the first spell costs 2 less again: {Cost(player, "CS2_023")}");
        EndTurn(game);
        Check(LoveCount(player) == 0 && Cost(player, "CS2_023") == 3, "ending a turn without playing a spell removes Love Everlasting and its discount");
        EndTurn(game);
        Check(LoveCount(player) == 0 && Cost(player, "CS2_023") == 3 && Cost(player, "CS2_172") == 2, "it does not come back on later turns");
    }

    // 快照：虚触侍从、真爱永恒的附魔、暗影布缝针和挂起的暗中生长选择同时在一局里，存一份、读回来都还在，
    // 读回后作答照样抽牌，英雄受伤照样多 1 点。
    private static void Snapshots()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(game, player, "ETC_335", "SW_012", "LEG_CS3_028");
        DeckOfOnly(player, "CS2_168", "CS2_024", "CS2_029");
        var attendant = Summon(player, "SW_446");
        Play(player, "ETC_335");
        Play(player, "SW_012");
        Play(player, "LEG_CS3_028");
        var pending = player.Choice;
        Check(pending != null && pending.Choices.Count == 2 && LoveCount(player) == 1 && player.Hero.Weapon?.Card.Id == "SW_012",
            "the game holds the attendant, the enchantment, the weapon and a pending choice");
        byte[] bytes = game.SaveSnapshot();
        var loaded = Game.LoadSnapshot(bytes);
        var me = loaded.Player1;
        var kept = me.Choice;
        Check(kept != null && kept.DecisionId == pending.DecisionId && kept.Choices.SequenceEqual(pending.Choices), "the loaded game keeps the same pending choice");
        Check(BoardIds(me).SequenceEqual(new[] { "SW_446" }) && LoveCount(me) == 1 && me.Hero.Weapon?.Card.Id == "SW_012",
            $"the attendant, the enchantment and the weapon survive the round-trip: [{Join(BoardIds(me))}], {LoveCount(me)}, {me.Hero.Weapon?.Card.Id}");
        var after = loaded.GetPendingDecisions().Single(d => d.ControllerId == me.Id);
        int fireball = pending.Choices.First(id => loaded.IdEntityDic[loaded.IdEntityDic[id][DiscoverRealRules.BoundEntity]].Card.Id == "CS2_029");
        Check(loaded.TryAnswer(new DecisionAnswer(after.Id, me.Id, new[] { fireball }), out var error), "answering the loaded choice is accepted: " + error);
        Check(me.HandZone.Count == 1 && me.HandZone.Single().Card.Id == "CS2_029" && me.Choice == null, $"the loaded game draws the chosen Fireball: [{Join(me.HandZone.Select(c => c.Card.Id))}]");
        me.Hero.TakeDamage(me.Hero, 1);
        Check(me.Hero.Health == 28, $"the attendant still adds 1 in the loaded game: {me.Hero.Health}");
    }

    // 冒烟局：两副牌表都由这一批能打出的牌加填充牌组成（填充牌是 CS2_172 血沼迅猛龙和 CS2_182 雪人），
    // 牧师英雄，贪心对贪心、固定种子，先手轮流。照 LeagueSelfPlayProof 的做法：每一步之后查不变量，
    // 每局都要打完、有一边赢，这一批每张牌至少被打出过一次。
    private static void Smoke()
    {
        var all = SmokeDeck("priest-1 all", ("SCH_514", 2), ("DEEP_026", 2), ("NX2_019", 2), ("SW_446", 2), ("SW_448", 1), ("TOY_381", 2),
            ("VAC_419", 2), ("SW_012", 2), ("SW_444", 2), ("JAM_022", 1), ("TSC_210", 1), ("DEEP_025", 1), ("SW_441", 1), ("LEG_CS3_028", 1),
            ("VAC_457", 1), ("ETC_335", 1), ("CS2_172", 3), ("CS2_182", 3));
        // 只带暗影法术的一副：黑暗主教本尼迪塔斯在对局里真的进入暗影形态（带全部 16 张的那副有非暗影法术，进不了）。
        var shadow = SmokeDeck("priest-1 shadow", ("SCH_514", 2), ("NX2_019", 2), ("VAC_419", 2), ("SW_012", 2), ("SW_444", 2), ("JAM_022", 1),
            ("LEG_CS3_028", 2), ("VAC_457", 2), ("SW_446", 2), ("SW_448", 1), ("TOY_381", 2), ("CS2_172", 5), ("CS2_182", 5));
        foreach (var deck in new[] { all, shadow })
            Check(deck.Cards.Count == 30 && deck.Cards.All(card => card.Implemented),
                $"the deck list {deck.Id} holds 30 cards, each with a behaviour: {deck.Cards.Count} cards");

        var played = new Dictionary<string, int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        bool shadowform = false, wrongSide = false;
        for (int seed = 1; seed <= SmokeSeeds; seed++)
        {
            var spec = new GameSpec(all, shadow, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) =>
                {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    if (game.Player2.Hero.HeroPower.Card.Id == "EX1_625t") shadowform = true;
                    if (game.Player1.Hero.HeroPower.Card.Id == "EX1_625t") wrongSide = true;
                },
                check: true);
            Check(result.Finished, $"greedy smoke game, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2, $"greedy smoke game, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  {SmokeSeeds} smoke games (all cards vs shadow spells only) in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        Check(shadowform, "Darkbishop Benedictus put the shadow deck's player into Shadowform during the games");
        Check(!wrongSide, "the deck with non-Shadow spells never enters Shadowform");
        var never = BatchCards.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {SmokeSeeds} smoke games: {Join(never)}");
        Console.WriteLine($"  every card of the batch was played; the least played one was played {BatchCards.Min(id => played[id])} times");
    }

    // 用引擎自带的 DeckSerializer 拼一副牌表字符串（和游戏里复制出来的一样），再照模拟器的入口读回 DeckList。
    private static LeagueSim.DeckList SmokeDeck(string id, params (string Card, int Count)[] cards)
    {
        var deck = new Deck { HeroDbfId = Cards.FromId("HERO_09").AssetId, Format = FormatType.FT_WILD };
        foreach (var (card, count) in cards) deck.CardDbfIds[Cards.FromId(card).AssetId] = count;
        return LeagueSim.DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }
}
