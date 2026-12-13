using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 术士（batch-12-warlock）26 张联赛卡的行为，登记在 Sets/League/LeagueCards.cs。
// 清单里的 DRG_204 暗黑天穹、ULD_717 火焰瘟疫不在这一批、也没有断言：M3 第一批在 main 的
// Sets/DRG/DragonsCards.cs、Sets/ULDUM/UldumCards.cs 里各有一份登记（真行为，LeagueDarkSkiesProof、
// LeaguePlagueOfFlamesProof 在那边钉）；同一个 dbfId 只能登记一次，本分支再登记会在合并后把整张
// 卡表炸掉（DRG_056 的坑）。所以在那次合并落地之前，本分支单独跑对局时这两张卡还没有行为。
// 每张卡按文本钉住数值、目标和触发时机；最后是冒烟局：双方用“这一批加填充牌”的牌表贪心对贪心打 40 局。
// 帮助函数借用 LeagueWarrior1Proof / LeagueCardsProof 的（SetHand、Summon），两边都是术士英雄（HERO_07）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueWarlockProof
{
    // 这一批的 26 张卡（登记过的行为）。
    private static readonly string[] Batch = {
        "VAC_951", "ETC_071", "ETC_085", "WW_091", "BAR_910", "BAR_913", "TTN_932", "ETC_084",
        "SCH_158", "AV_285", "TTN_460", "CS3_003", "JAM_031", "SCH_702", "GIFT_11",
        "DEEP_030", "DEEP_032", "MIS_707", "RLK_539", "SW_091", "TTN_462",
        "YOP_033", "RLK_533", "SW_089", "TOY_883", "WORK_009"
    };

    // 会进场或有定义的衍生牌（附魔也算，登记了行为）。
    private static readonly string[] Derived = {
        "VAC_951t", "VAC_951t2", "ETC_085t", "ETC_085t2", "ETC_085t3", "ETC_085t4", "ETC_085t6",
        "ETC_085t7", "ETC_085t8", "ETC_t8t", "ETC_085e", "ETC_085e2", "WW_044t",
        "SCH_158e", "SCH_158e2", "JAM_031e", "SCH_702e", "SW_091t", "SW_091t3", "SW_091t4", "SW_091t5"
    };

    [GroupProof("league-warlock")]
    internal static void Run()
    {
        Registered();
        HealthDrink();
        Rin();
        SymphonyOfSins();
        Popgar();
        BarrelOfSludge();
        Grimoire();
        Altar();
        ChaoticConsumption();
        FelstringHarp();
        DemonicStudies();
        FullBlownEvil();
        MortalEradication();
        FelsoulJailer();
        Reverberations();
        Felosophy();
        GuldaNsGift();
        ElementiumGeode();
        Soulfreeze();
        MassProduction();
        DarkKhan();
        DemonSeed();
        TamsinRedirect();
        ImprisonedHorror();
        Backfire();
        ScourgeSupplies();
        EntitledCustomer();
        TableFlip();
        Imployee();
        Smoke();
        Console.WriteLine("PASS league warlock: \"Health\" Drink deals 3 lifesteal damage and refills one drink"
            + " per play until the last cup is gone; Rin's deathrattle makes both players draw 2, discard 2 and"
            + " burn the top 2 of their decks; Symphony of Sins casts one Movement of the discover and shuffles"
            + " the other six into the deck; Pop'gar cuts Fel spells by 2 with Lifesteal and gets two Barrels of"
            + " Sludge, which hit the lowest-Health enemy when played, discarded or destroyed; Grimoire of"
            + " Sacrifice destroys a friendly minion for 2 to all enemy minions; Altar of Fire burns the top 3"
            + " of both decks; Chaotic Consumption trades a chosen friendly minion for the targeted enemy;"
            + " Felstring Harp turns damage on your turn into a 2 Health restore and one Durability; Demonic"
            + " Studies discovers a Demon and discounts the next one by 1; Full-Blown Evil splits 5 damage and"
            + " repeats until end of turn; Mortal Eradication splits 5 damage and heals 2 per kill; Felsoul"
            + " Jailer discards a random enemy minion and returns it on death; Reverberations summons a copy and"
            + " both die after taking damage; Felosophy copies the cheapest Demon and Outcast buffs both +1/+1;"
            + " Gul'dan's Gift discovers a Temporary Mortal Coil, Siphon Soul or Twisting Nether; Elementium"
            + " Geode draws and self-hits 2 on Battlecry and Deathrattle; Soulfreeze freezes a minion and its"
            + " neighbors and hits the hero per frozen minion; Mass Production draws 2, self-hits 3 and shuffles"
            + " two copies; Dar'Khan Drathir drains 6 from the enemy hero at his owner's end of turn; the Demon"
            + " Seed questline pays its 3-damage lifesteal rewards and ends with Blightborn Tamsin redirecting"
            + " damage on your turn to the opponent; Imprisoned Horror discounts by 1 per damage taken on your"
            + " turns; Backfire draws 3 and self-hits 3; Scourge Supplies draws 3 and discards a chosen one;"
            + " Entitled Customer hits all other minions for the hand size; Table Flip sweeps 3 and costs 1"
            + " less per other card in hand; Imployee of the Month grants Lifesteal;"
            + " smoke games with the batch finish with the invariants holding and every card played");
    }

    // ------------------------------------------------------------------ 帮助函数

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static IPlayable InHand(Controller player, string id) => player.HandZone.FirstOrDefault(c => c.Card.Id == id);

    // entity 身上挂着的卡牌 ID 为 id 的附魔张数；一个附魔都没有时 AppliedEnchantments 是 null。
    private static int Enchantments(IEntity entity, string id) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    // 两边都是术士英雄（HERO_07）的联赛对局：固定种子、不洗牌、跳过换牌，到一号玩家第一回合的行动阶段。
    private static Game NewGame(IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var warlock = Cards.FromId("HERO_07");
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = warlock, Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = warlock, Player2HeroClass = CardClass.WARLOCK,
            Player1StartingHand = hand1?.ToList(), Player1Deck = (deck1 ?? deck).ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = (deck2 ?? deck).ToList() });
        game.StartGame();
        return game;
    }

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标。法力顶满 10。
    private static void Play(Game game, Controller player, string id, int target = -1)
    {
        var source = InHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void SetHand(Game game, Controller player, params string[] ids) =>
        LeagueCardsProof.SetHand(game, player, ids);

    private static void Pass(Game game, Controller player) =>
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    // 杀一只随从，走引擎自己的死亡结算。
    private static void Kill(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    // 在 player 的回合给 player 的英雄来 amount 点伤害（英雄自己是来源：本方来源的伤才进任务监听）。
    private static void DamageOwnHero(Controller player, int amount)
    {
        player.Hero.TakeDamage(player.Hero, amount);
        player.Game.DeathProcessingAndAuraUpdate();
    }

    private static void HealOwnHero(Controller player, int amount) =>
        new HealTask(amount, EntityType.HERO).Process(player.Game, player, player.Hero, null, new TaskStack());

    // 挂起的配方选择（发现、乐章、友方祭品这一类）：恰好一个，由 TryAnswer 回答。
    private static PendingDecision SinglePending(Game game)
    {
        var pending = game.GetPendingDecisions().Where(d => d.Kind != DecisionKind.Options).ToArray();
        Check(pending.Length == 1, $"exactly one choice is pending: {pending.Length}");
        return pending[0];
    }

    private static IPlayable[] Offered(Game game, PendingDecision pending) =>
        pending.Options.Select(o => game.IdEntityDic[o.EntityId]).ToArray();

    private static void Answer(Game game, PendingDecision pending, int entityId) =>
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { entityId }), out string error),
            "answering the pending choice succeeds: " + error);

    // ------------------------------------------------------------------ 登记

    private static void Registered()
    {
        foreach (string id in Batch)
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
        foreach (string id in Derived)
            Check(Cards.FromId(id) != null && Cards.FromId(id).Implemented, id + " has a definition and a behaviour");
    }

    // ------------------------------------------------------------------ 「健康」饮料

    // “健康”饮品（VAC_951）：吸血，对一个随从 3 点；每打一杯少一杯，剩下的杯数在手里。
    private static void HealthDrink()
    {
        var game = NewGame(hand1: new[] { "VAC_951" });
        var p1 = game.Player1;
        var first = Summon(game.Player2, "CS2_168");
        var second = Summon(game.Player2, "CS2_168");
        var third = Summon(game.Player2, "CS2_168");
        DamageOwnHero(p1, 5);
        Play(game, p1, "VAC_951", first.Id);
        Check(first.Zone == game.Player2.GraveyardZone, "the first drink's 3 damage kills the 1-Health minion");
        Check(p1.Hero.Health == 30 - 5 + 3, "the drink's Lifesteal restores 3 Health");
        Check(InHand(p1, "VAC_951t") != null && !p1.HandZone.Any(c => c.Card.Id == "VAC_951"),
            "the second drink (2 left) refills the hand slot");
        Play(game, p1, "VAC_951t", second.Id);
        Check(second.Zone == game.Player2.GraveyardZone, "the second drink deals 3 more");
        Check(InHand(p1, "VAC_951t2") != null && !p1.HandZone.Any(c => c.Card.Id == "VAC_951t"),
            "the last drink (last cup) refills the hand slot");
        Check(p1.Hero.Health == 30, "the second drink's heal caps the hero at full Health");
        Play(game, p1, "VAC_951t2", third.Id);
        Check(third.Zone == game.Player2.GraveyardZone, "the last drink deals 3 more");
        Check(!p1.HandZone.Any(c => c.Card.Id.StartsWith("VAC_951")), "after the last cup the bottle is gone");
    }

    // ------------------------------------------------------------------ 末日管弦家林恩

    // 末日管弦家林恩（ETC_071）：亡语双方各抽 2、各弃 2、各毁牌库顶 2。
    private static void Rin()
    {
        var game = NewGame(hand1: new[] { "CS2_168", "CS2_168", "CS2_168" },
            hand2: new[] { "CS2_168", "CS2_168", "CS2_168" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var rin = Summon(p1, "ETC_071");
        int deck1 = p1.DeckZone.Count, deck2 = p2.DeckZone.Count;
        int grave1 = p1.GraveyardZone.Count, grave2 = p2.GraveyardZone.Count;
        int hand1 = p1.HandZone.Count, hand2 = p2.HandZone.Count;
        Kill(rin);
        Check(p1.DeckZone.Count == deck1 - 4 && p2.DeckZone.Count == deck2 - 4,
            "both players draw 2 and then burn the top 2 cards of their decks");
        // 各家墓地正好多 4 张（2 张弃掉的手牌 + 2 张烧掉的牌库顶）；p1 还有林自己。
        // 对手的随机弃牌可能弃到幸运币（二号位的开场手牌里有一枚），所以不按卡名数。
        Check(p1.GraveyardZone.Count == grave1 + 5 && p2.GraveyardZone.Count == grave2 + 4,
            "each player's 2 burnt deck cards and 2 discarded hand cards reach the graveyard (plus Rin on p1's side)");
        Check(p1.HandZone.Count == hand1 && p2.HandZone.Count == hand2,
            "each player drew 2 and discarded 2, so the hand size is unchanged");
    }

    // ------------------------------------------------------------------ 罪孽交响曲

    // 罪孽交响曲（ETC_085）：发现并演奏一段乐章，其余六段洗进牌库。
    private static void SymphonyOfSins()
    {
        var game = NewGame(hand1: new[] { "ETC_085" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        DamageOwnHero(p1, 10);
        Play(game, p1, "ETC_085");
        var pending = SinglePending(game);
        Check(Offered(game, pending).Length == 7, "the discover offers the seven Movements");
        var desire = Offered(game, pending).First(c => c.Card.Id == "ETC_085t6");
        int deckCount = p1.DeckZone.Count;
        // 卡面说「发现并演奏一段」：选完发「在你发现一张牌后」，带着选中的那段（标记在准备步骤里做）。
        var listener = new MechanicProof.DiscoverListener(p1);
        Answer(game, pending, desire.Id);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == desire.Id,
            $"the pick raises the after-Discover event once with the picked Movement: {listener.Raised}, sender {listener.LastSenderId}");
        Check(p1.DeckZone.Count == deckCount + 6, "the other six Movements shuffle into the deck");
        Check(new[] { "ETC_085t", "ETC_085t2", "ETC_085t3", "ETC_085t4", "ETC_085t7", "ETC_085t8" }
                .All(id => p1.DeckZone.Count(c => c.Card.Id == id) == 1),
            "each of the six unplayed Movements is in the deck once");
        Check(p2.Hero.Health == 30 - 6, "the played Movement of Desire deals 6 to the enemy hero");
        Check(p1.Hero.Health == 30 - 10 + 6, "Desire's Lifesteal restores 6");
        Check(!p1.HandZone.Any(c => c.Card.Id.StartsWith("ETC_085t")), "no Movement stays in the hand");
    }

    // ------------------------------------------------------------------ 腐臭淤泥波普加

    // 腐臭淤泥波普加（WW_091）：邪能法术 -2 费且带吸血；战吼拿两张淤泥桶。
    // 邪恶入骨是邪能学派、本身没有吸血——施放它演示吸血的给予；反噬是火焰派，不受光环影响。
    private static void Popgar()
    {
        var game = NewGame(hand1: new[] { "WW_091", "AV_285", "YOP_033" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(InHand(p1, "AV_285").Cost == 3, "the Fel spell costs 3 without Pop'gar");
        Summon(p2, "CS2_200");
        Summon(p2, "CS2_200");
        Play(game, p1, "WW_091");
        Check(p1.HandZone.Count(c => c.Card.Id == "WW_044t") == 2, "the Battlecry gets two Barrels of Sludge");
        Check(InHand(p1, "AV_285").Cost == 1, "Pop'gar cuts the Fel spell's Cost by 2");
        Check(InHand(p1, "YOP_033").Cost == 3, "a non-Fel spell keeps its Cost");
        DamageOwnHero(p1, 10);
        var ogres = p2.BoardZone.GetAll();
        int ogreHealth = ogres[0].Health + ogres[1].Health;
        Play(game, p1, "AV_285");
        Check(ogreHealth - (ogres[0].Health + ogres[1].Health) == 5,
            "the cast Fel spell deals its 5 split damage");
        Check(p1.Hero.Health == 20 + 5, "Pop'gar grants the cast Fel spell Lifesteal: 5 damage heals 5");
        Play(game, p1, "YOP_033");
        Check(p1.Hero.Health == 25 - 3, "a non-Fel spell gains neither the discount nor Lifesteal");
    }

    // ------------------------------------------------------------------ 淤泥桶

    // 淤泥桶（WW_044t）：打出、弃掉或销毁时，对生命值最低的敌人 4 点。
    private static void BarrelOfSludge()
    {
        var game = NewGame(hand1: new[] { "WW_044t", "WW_044t" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var small = Summon(p2, "CS2_168");   // 1 血，全场最低
        int heroHealth = p2.Hero.Health;
        Play(game, p1, "WW_044t");
        Check(small.Zone == p2.GraveyardZone, "the played barrel's 4 damage kills the lowest-Health minion");
        Check(p2.Hero.Health == heroHealth, "the enemy hero is untouched while a lower-Health minion lives");
        var barrel = InHand(p1, "WW_044t");
        heroHealth = p2.Hero.Health;
        Generic.DiscardBlock(p1, barrel);
        game.DeathProcessingAndAuraUpdate();
        Check(p2.Hero.Health == heroHealth - 4, "the discarded barrel hits the lowest-Health enemy (the hero)");
    }

    // ------------------------------------------------------------------ 牺牲魔典

    // 牺牲魔典（BAR_910）：消灭一个友方随从，对所有敌方随从 2 点。
    private static void Grimoire()
    {
        var game = NewGame(hand1: new[] { "BAR_910" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var victim = Summon(p1, "CS2_168");
        var enemy = Summon(p2, "CS2_200");   // 6/7，吃得下 2 点
        int enemyHealth = enemy.Health;
        Play(game, p1, "BAR_910", victim.Id);
        Check(victim.Zone == p1.GraveyardZone, "the friendly minion is destroyed");
        Check(enemy.Damage == 2 && p2.Hero.Health == 30, "all enemy minions take 2, the hero is untouched");
        Check(enemy.Health == enemyHealth - 2, "the enemy minion lost 2 Health");
    }

    // ------------------------------------------------------------------ 火焰祭坛

    // 火焰祭坛（BAR_913）：摧毁双方牌库顶的三张牌。
    private static void Altar()
    {
        var game = NewGame(hand1: new[] { "BAR_913" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        foreach (var player in new[] { p1, p2 })
        {
            player.DeckZone.PutOnTop(Entity.FromCard(player, Cards.FromId("CS2_168")));
            player.DeckZone.PutOnTop(Entity.FromCard(player, Cards.FromId("CS2_168")));
            player.DeckZone.PutOnTop(Entity.FromCard(player, Cards.FromId("CS2_168")));
        }
        int deck1 = p1.DeckZone.Count, deck2 = p2.DeckZone.Count;
        Play(game, p1, "BAR_913");
        Check(p1.DeckZone.Count == deck1 - 3 && p2.DeckZone.Count == deck2 - 3,
            "both players lose the top 3 cards of their decks");
        Check(p1.GraveyardZone.Count(c => c.Card.Id == "CS2_168") == 3 && p2.GraveyardZone.Count(c => c.Card.Id == "CS2_168") == 3,
            "the burnt cards reach both graveyards");
    }

    // ------------------------------------------------------------------ 混乱吞噬

    // 混乱吞噬（TTN_932）：消灭一个友方随从以消灭一个敌方随从。
    private static void ChaoticConsumption()
    {
        var game = NewGame(hand1: new[] { "TTN_932" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var friendly = Summon(p1, "CS2_168");
        var enemy = Summon(p2, "CS2_168");
        Play(game, p1, "TTN_932", enemy.Id);
        var pending = SinglePending(game);
        Check(Offered(game, pending).Single().Id == friendly.Id,
            "the friendly minion is the only sacrifice on offer");
        Answer(game, pending, friendly.Id);
        game.DeathProcessingAndAuraUpdate();
        Check(friendly.Zone == p1.GraveyardZone && enemy.Zone == p2.GraveyardZone,
            "the sacrifice and the targeted enemy minion are both destroyed");
    }

    // ------------------------------------------------------------------ 邪弦竖琴

    // 邪弦竖琴（ETC_084）：自己的回合英雄将受到伤害时改成恢复 2 点，武器失去 1 点耐久。
    private static void FelstringHarp()
    {
        var game = NewGame(hand1: new[] { "ETC_084" });
        var p1 = game.Player1;
        DamageOwnHero(p1, 5);
        Play(game, p1, "ETC_084");
        var weapon = p1.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "ETC_084", "the Harp is equipped");
        DamageOwnHero(p1, 3);
        Check(p1.Hero.Health == 30 - 5 + 2, "the Harp restores 2 instead of the damage on your turn");
        Check(weapon.Durability == 2, "each intercepted hit costs 1 Durability");
        DamageOwnHero(p1, 3);
        Check(p1.Hero.Health == 30 - 5 + 4 && weapon.Durability == 1, "the Harp keeps intercepting");
        Pass(game, p1);
        p1.Hero.TakeDamage(game.Player2.Hero, 2);   // 对手的回合：琴不拦
        game.DeathProcessingAndAuraUpdate();
        Check(p1.Hero.Health == 30 - 5 + 4 - 2, "on the opponent's turn the damage lands normally");
    }

    // ------------------------------------------------------------------ 恶魔研习

    // 恶魔研习（SCH_158）：发现一张恶魔牌；你的下一张恶魔牌 -1 费。
    private static void DemonicStudies()
    {
        var game = NewGame(hand1: new[] { "SCH_158" });
        var p1 = game.Player1;
        Play(game, p1, "SCH_158");
        var pending = SinglePending(game);
        Check(Offered(game, pending).Length == 3 && Offered(game, pending).All(c => c.Card.IsRace(Race.DEMON)),
            "the discover offers three Demons");
        var chosen = Offered(game, pending)[0];
        int printed = chosen.Card.Cost;
        Answer(game, pending, chosen.Id);
        var inHand = p1.HandZone.First(c => c.Card.Id == chosen.Card.Id);
        Check(inHand != null, "the discovered Demon joins the hand");
        Check(inHand.Cost == Math.Max(0, printed - 1), "the discovered Demon costs 1 less");
        Check(Enchantments(p1, "SCH_158e") == 1, "the next-Demon discount enchantment sits on the player");
        SetHand(game, p1, "CS2_168");
        Check(InHand(p1, "CS2_168").Cost == Cards.FromId("CS2_168").Cost, "a non-Demon card keeps its Cost");
    }

    // ------------------------------------------------------------------ 邪恶入骨

    // 邪恶入骨（AV_285）：5 点随机分配到敌方随从，本回合可重复。
    private static void FullBlownEvil()
    {
        var game = NewGame(hand1: new[] { "AV_285" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var a = Summon(p2, "CS2_200");   // 6/7，吃不满 5 点的分摊
        var b = Summon(p2, "CS2_200");
        int before = a.Health + b.Health;
        Play(game, p1, "AV_285");
        Check(before - (a.Health + b.Health) == 5, "5 damage is split among the enemy minions");
        var repeat = InHand(p1, "AV_285");
        Check(repeat != null && repeat[GameTag.GHOSTLY] == 1, "a repeatable copy waits in the hand");
        Play(game, p1, "AV_285");
        Check(before - (a.Health + b.Health) == 10, "the copy splits 5 more this turn");
        Pass(game, p1);
        Check(!p1.HandZone.Any(c => c.Card.Id == "AV_285"), "the repeatable copy leaves the hand at end of turn");
    }

    // ------------------------------------------------------------------ 致命诛灭

    // 致命诛灭（TTN_460）：5 点随机分配，每消灭一个随从为英雄恢复 2 点。
    private static void MortalEradication()
    {
        var game = NewGame(hand1: new[] { "TTN_460" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        for (int i = 0; i < 5; i++) Summon(p2, "CS2_168");   // 1 血，一发一个
        DamageOwnHero(p1, 10);
        int heroHealth = p1.Hero.Health;
        Play(game, p1, "TTN_460");
        Check(p2.BoardZone.GetAll().Length == 0, "the 5 split damage kills all five 1-Health minions");
        Check(p1.Hero.Health == heroHealth + 10, "each of the 5 kills restores 2 Health to the hero");
    }

    // ------------------------------------------------------------------ 邪魂狱卒

    // 邪魂狱卒（CS3_003）：战吼让对手随机弃一张随从牌；亡语移回弃掉的牌。
    private static void FelsoulJailer()
    {
        var game = NewGame(hand1: new[] { "CS3_003" },
            hand2: new[] { "CS2_168", "CS2_168", "CS2_168" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        int hand2 = p2.HandZone.Count;
        int graveMinions = p2.GraveyardZone.Count(c => c.Card.Type == CardType.MINION);
        Play(game, p1, "CS3_003");
        var jailer = p1.BoardZone.GetAll().First(m => m.Card.Id == "CS3_003");
        Check(p2.HandZone.Count == hand2 - 1
            && p2.GraveyardZone.Count(c => c.Card.Type == CardType.MINION) == graveMinions + 1,
            "the Battlecry discards a random enemy minion");
        var discarded = p2.GraveyardZone.First(c => c.Card.Type == CardType.MINION);
        Kill(jailer);
        Check(discarded.Zone == p2.HandZone, "the Deathrattle returns the discarded minion to the hand");
    }

    // ------------------------------------------------------------------ 回荡混响

    // 回荡混响（JAM_031）：召唤一个随从的复制；复制和本体都死于受到伤害。
    private static void Reverberations()
    {
        var game = NewGame(hand1: new[] { "JAM_031" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var original = Summon(p1, "CS2_168");
        Play(game, p1, "JAM_031", original.Id);
        var copy = p1.BoardZone.GetAll().First(m => m.Id != original.Id && m.Card.Id == original.Card.Id);
        Check(copy != null, "a copy of the minion joins the board");
        Check(Enchantments(original, "JAM_031e") == 1 && Enchantments(copy, "JAM_031e") == 1,
            "both the original and the copy carry the echo enchantment");
        copy.TakeDamage(copy, 1);
        game.DeathProcessingAndAuraUpdate();
        Check(copy.Zone == p1.GraveyardZone, "the copy dies after taking damage");
        Check(original.Zone == p1.BoardZone, "the original survives its copy's damage");
        original.TakeDamage(original, 1);
        game.DeathProcessingAndAuraUpdate();
        Check(original.Zone == p1.GraveyardZone, "the original dies after taking damage");
        Check(p2.BoardZone.GetAll().Length == 0, "the enemy board is untouched");
    }

    // ------------------------------------------------------------------ 邪能学说

    // 邪能学说（SCH_702）：复制手牌中费用最低的恶魔牌；流放时两张 +1/+1。
    private static void Felosophy()
    {
        var game = NewGame(hand1: new[] { "CS2_168", "CS2_168", "CS2_168", "CS2_168" });
        var p1 = game.Player1;
        SetHand(game, p1, "SCH_702", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS3_003");
        int handCount = p1.HandZone.Count;
        Play(game, p1, "SCH_702");
        Check(p1.HandZone.Count == handCount, "the copy joins the hand (the played copy of the spell left it)");
        var copies = p1.HandZone.Where(c => c.Card.Id == "CS3_003").ToArray();
        Check(copies.Length == 2, "the cheapest Demon in hand (Felsoul Jailer) is now there twice");
        Check(copies.All(c => Enchantments(c, "SCH_702e") == 1),
            "played from the edge, both Demons carry the +1/+1 enchantment");
        // 非流放：恶魔在手牌中间时复制不带增益。
        var game2 = NewGame(hand1: new[] { "CS2_168", "CS2_168", "CS2_168", "CS2_168" });
        var p1b = game2.Player1;
        SetHand(game2, p1b, "CS2_168", "CS2_168", "SCH_702", "CS3_003", "CS2_168");
        Play(game2, p1b, "SCH_702");
        var copy = p1b.HandZone.Last(c => c.Card.Id == "CS3_003");
        Check(Enchantments(copy, "SCH_702e") == 0, "played from the middle, the copy stays unbuffed");
    }

    // ------------------------------------------------------------------ 古尔丹的礼物

    // 古尔丹的礼物（GIFT_11）：发现一张临时的死亡缠绕、灵魂虹吸或扭曲虚空。
    private static void GuldaNsGift()
    {
        var game = NewGame(hand1: new[] { "GIFT_11" });
        var p1 = game.Player1;
        Play(game, p1, "GIFT_11");
        var pending = SinglePending(game);
        var offers = Offered(game, pending);
        Check(offers.Length == 3 && offers.Select(c => c.Card.Id).OrderBy(id => id)
                .SequenceEqual(new[] { "EX1_302", "EX1_309", "EX1_312" }),
            "the discover offers Mortal Coil, Siphon Soul and Twisting Nether");
        Answer(game, pending, offers[0].Id);
        var taken = p1.HandZone.First(c => c.Card.Id == offers[0].Card.Id);
        Check(TemporaryRules.IsTemporary(taken), "the discovered card is Temporary");
    }

    // ------------------------------------------------------------------ 源质晶簇

    // 源质晶簇（DEEP_030）：战吼和亡语都是抽一张、对英雄 2 点。
    private static void ElementiumGeode()
    {
        var game = NewGame(hand1: new[] { "DEEP_030" });
        var p1 = game.Player1;
        int handCount = p1.HandZone.Count;
        int deckCount = p1.DeckZone.Count;
        Play(game, p1, "DEEP_030");
        var geode = p1.BoardZone.GetAll().First(m => m.Card.Id == "DEEP_030");
        Check(p1.Hero.Health == 28, "the Battlecry deals 2 to its own hero");
        Check(p1.HandZone.Count == handCount && deckCount == p1.DeckZone.Count + 1,
            "the Battlecry draws a card");
        Kill(geode);
        Check(p1.Hero.Health == 26 && p1.DeckZone.Count == deckCount - 2,
            "the Deathrattle draws a card and deals 2 more to its own hero");
    }

    // ------------------------------------------------------------------ 灵魂冻结

    // 灵魂冻结（DEEP_032）：冻结一个随从及其相邻随从；按冻结数对自己的英雄造成伤害。
    private static void Soulfreeze()
    {
        var game = NewGame(hand1: new[] { "DEEP_032" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var left = Summon(p2, "CS2_168");
        var middle = Summon(p2, "CS2_168");
        var right = Summon(p2, "CS2_168");
        Play(game, p1, "DEEP_032", middle.Id);
        Check(new[] { left, middle, right }.All(m => m.IsFrozen), "the minion and its neighbors are frozen");
        Check(p1.Hero.Health == 27, "the hero takes 1 damage per frozen minion");
        Check(p2.Hero.Health == 30, "the enemy hero is untouched");
    }

    // ------------------------------------------------------------------ 批量生产

    // 批量生产（MIS_707）：抽两张，对英雄 3 点，两张复制洗入牌库。
    private static void MassProduction()
    {
        var game = NewGame(hand1: new[] { "MIS_707" });
        var p1 = game.Player1;
        int deckCount = p1.DeckZone.Count;
        int handCount = p1.HandZone.Count;
        Play(game, p1, "MIS_707");
        Check(p1.Hero.Health == 27, "the spell deals 3 to its own hero");
        Check(p1.HandZone.Count == handCount + 1, "drawing 2 minus the played card nets one card");
        Check(p1.DeckZone.Count(c => c.Card.Id == "MIS_707") == 2 && p1.DeckZone.Count == deckCount,
            "two copies shuffle into the deck (the two draws came out of it)");
    }

    // ------------------------------------------------------------------ 达尔坎·德拉希尔

    // 达尔坎·德拉希尔（RLK_539）：吸血；回合结束时对敌方英雄 6 点。
    private static void DarkKhan()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var p2 = game.Player2;
        DamageOwnHero(p1, 10);
        Summon(p1, "RLK_539");
        Check(p2.Hero.Health == 30, "nothing happens until the turn ends");
        Pass(game, p1);
        Check(p2.Hero.Health == 24, "the end of Dar'Khan's owner's turn deals 6 to the enemy hero");
        Check(p1.Hero.Health == 30 - 10 + 6, "Dar'Khan's Lifesteal restores 6");
        Pass(game, p2);
        Check(p2.Hero.Health == 24, "the opponent's end of turn is not Dar'Khan's trigger");
    }

    // ------------------------------------------------------------------ 恶魔之种任务线

    // 恶魔之种（SW_091）：三段任务线，每段在你的回合受到 12 点伤害；前两段奖励吸血打 3，
    // 末段把枯萎化身塔姆辛放进手牌。2026-12-13 起换段照线上走（owner 的决定，questline-step）：
    // 下一段不再进手牌再打出，而是当场装进任务位（QuestRules.InstallNextStep）；
    // 期望值因此改过：换段不花费用、不经手牌，三段只打一次恶魔之种，连吃三轮 12 点伤害走完全程。
    private static void DemonSeed()
    {
        var game = NewGame(hand1: new[] { "SW_091" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        Play(game, p1, "SW_091");
        // 现代任务挂在 SecretZone.ModernQuests（SecretZone.Add 单独收），不走基础枚举。
        Check(p1.SecretZone.ModernQuests.Any(q => q.Card.Id == "SW_091"), "the Demon Seed installs as a quest");
        DamageOwnHero(p1, 6);
        Check(p1.SecretZone.ModernQuests.Any(q => q.Card.Id == "SW_091"), "six damage leaves the step short of twelve");
        DamageOwnHero(p1, 6);
        Check(!p1.SecretZone.ModernQuests.Any(q => q.Card.Id == "SW_091"), "twelve damage completes the first step");
        var stageTwo = p1.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == "SW_091t");
        Check(stageTwo != null && stageTwo.Zone == p1.SecretZone && stageTwo[GameTag.QUEST_PROGRESS] == 0
            && stageTwo[GameTag.QUEST_PROGRESS_TOTAL] == 12,
            "Establish the Link is put into the quest slot at 0/12, not into the hand");
        Check(p2.Hero.Health == 27, "the first reward deals 3 lifesteal damage to the enemy hero");
        Check(p1.Hero.Health == 30 - 12 + 3, "the reward's Lifesteal restores 3");
        DamageOwnHero(p1, 12);
        Check(p1.SecretZone.ModernQuests.Any(q => q.Card.Id == "SW_091t3")
            && p1.GraveyardZone.Any(c => c.Card.Id == "SW_091t"),
            "twelve more damage completes the second step and Complete the Ritual installs as the third");
        Check(p2.Hero.Health == 24, "the second reward deals 3 more");
        HealOwnHero(p1, 20);
        DamageOwnHero(p1, 12);
        Check(!p1.SecretZone.ModernQuests.Any() && InHand(p1, "SW_091t4") != null,
            "the third step completes the questline and Blightborn Tamsin is the final reward in the hand");
    }

    // 枯萎化身塔姆辛（SW_091t4）：战吼后，你在你的回合受到的伤害改为伤害对手。
    private static void TamsinRedirect()
    {
        var game = NewGame(hand1: new[] { "SW_091t4" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        Play(game, p1, "SW_091t4");
        Check(Enchantments(p1, "SW_091t5") == 1, "the redirection enchantment sits on the player");
        DamageOwnHero(p1, 4);
        Check(p1.Hero.Health == 30, "on your turn the damage never lands on your hero");
        Check(p2.Hero.Health == 26, "it damages the opponent instead");
        Pass(game, p1);
        p1.Hero.TakeDamage(p2.Hero, 3);
        game.DeathProcessingAndAuraUpdate();
        Check(p1.Hero.Health == 27 && p2.Hero.Health == 26,
            "on the opponent's turn the damage lands normally");
    }

    // ------------------------------------------------------------------ 被禁锢的恐魔

    // 被禁锢的恐魔（TTN_462）：你每在你的回合受到 1 点伤害，费用 -1。
    private static void ImprisonedHorror()
    {
        var game = NewGame();
        var p1 = game.Player1;
        SetHand(game, p1, "TTN_462");
        Check(InHand(p1, "TTN_462").Cost == 9, "the Horror costs 9 before any damage");
        DamageOwnHero(p1, 5);
        Check(InHand(p1, "TTN_462").Cost == 4, "5 damage taken on your turns discounts it by 5");
        DamageOwnHero(p1, 3);
        Check(InHand(p1, "TTN_462").Cost == 1, "8 damage taken discounts it to 1");
    }

    // ------------------------------------------------------------------ 反噬

    // 赛车回火（YOP_033）：抽三张牌，对自己的英雄 3 点。
    private static void Backfire()
    {
        var game = NewGame(hand1: new[] { "YOP_033" });
        var p1 = game.Player1;
        int handCount = p1.HandZone.Count;
        Play(game, p1, "YOP_033");
        Check(p1.Hero.Health == 27, "Backfire deals 3 to its own hero");
        Check(p1.HandZone.Count == handCount + 2, "drawing 3 minus the played card nets two cards");
    }

    // ------------------------------------------------------------------ 天灾补给

    // 天灾补给（RLK_533）：抽三张牌，从中选择一张弃掉。
    private static void ScourgeSupplies()
    {
        var game = NewGame(hand1: new[] { "RLK_533", "CS2_168", "CS2_168" });
        var p1 = game.Player1;
        int handCount = p1.HandZone.Count;
        Play(game, p1, "RLK_533");
        var pending = SinglePending(game);
        Check(Offered(game, pending).Length == 3, "the choice covers the three drawn cards");
        var chosenId = Offered(game, pending)[1].Id;
        Answer(game, pending, chosenId);
        Check(p1.HandZone.Count == handCount + 1, "drawing 3 minus the played card plus the discard nets one card");
        var discarded = (IPlayable)game.IdEntityDic[chosenId];
        // 抽第三张时手牌可能正好满，烧掉的那张也进墓地，所以墓地张数不钉死；弃掉的就是选中的那张。
        Check(discarded.Zone == p1.GraveyardZone, "the chosen card is the one discarded");
    }

    // ------------------------------------------------------------------ 资深顾客

    // 资深顾客（SW_089）：战吼对所有其他随从造成等同于手牌数量的伤害。
    private static void EntitledCustomer()
    {
        var game = NewGame(hand1: new[] { "SW_089", "CS2_168", "CS2_168" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var friendly = Summon(p1, "CS2_200");   // 6/7，吃得下这点伤害
        var enemy = Summon(p2, "CS2_200");
        int handCount = p1.HandZone.Count;
        Play(game, p1, "SW_089");
        var customer = p1.BoardZone.GetAll().First(m => m.Card.Id == "SW_089");
        Check(friendly.Damage == handCount - 1 && enemy.Damage == handCount - 1,
            "both boards' other minions take damage equal to the hand size at resolution");
        Check(customer.Damage == 0, "the customer itself is untouched");
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "heroes are untouched");
    }

    // ------------------------------------------------------------------ 掀桌

    // 掀桌（TOY_883）：对所有敌方随从 3 点；每有一张其他手牌费用 -1。
    private static void TableFlip()
    {
        var game = NewGame(hand1: new[] { "TOY_883", "CS2_168", "CS2_168", "CS2_168" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(InHand(p1, "TOY_883").Cost == 10 - (p1.HandZone.Count - 1),
            "the Cost is 10 minus one per other card in hand");
        var enemy = Summon(p2, "CS2_200");   // 6/7，吃得下 3 点
        Play(game, p1, "TOY_883");
        Check(enemy.Damage == 3, "the flip deals 3 to all enemy minions");
        Check(p2.Hero.Health == 30, "the enemy hero is untouched");
    }

    // ------------------------------------------------------------------ 月度魔范员工

    // 月度魔范员工（WORK_009）：战吼使一个友方随从获得吸血。
    private static void Imployee()
    {
        var game = NewGame(hand1: new[] { "WORK_009" });
        var p1 = game.Player1;
        var minion = Summon(p1, "CS2_168");
        Play(game, p1, "WORK_009", minion.Id);
        Check(minion[GameTag.LIFESTEAL] == 1, "the Battlecry grants the friendly minion Lifesteal");
        Check(minion.Zone == p1.BoardZone, "the buffed minion stays on the board");
    }

    // ------------------------------------------------------------------ 冒烟局

    private static void Smoke()
    {
        var list = new List<string>(Batch) { "YOP_033", "YOP_033", "DEEP_032", "DEEP_032" };
        Check(list.Count == 30, $"the smoke deck lists 30 cards: {list.Count}");
        var played = SmokeGames(list, 40);
        var never = Batch.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in 40 smoke games: {string.Join(", ", never)}");
        Console.WriteLine("  every card of the batch was played: "
            + string.Join(", ", Batch.Select(id => $"{id} {played.GetValueOrDefault(id)}")));
    }

    // 双方用同一副牌表打 games 局：种子 1 起算，先手轮流，贪心对贪心，每一步之后查不变量。
    private static Dictionary<string, int> SmokeGames(List<string> list, int games)
    {
        var deckList = new Deck {
            HeroDbfId = Cards.FromId("HERO_07").AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = list.GroupBy(id => id).ToDictionary(group => Cards.FromId(group.Key).AssetId, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, false), "warlock-smoke", "warlock-smoke");
        Check(deck.Cards.Count == 30 && Batch.All(id => deck.Cards.Any(card => card.Id == id)),
            "the smoke deck enters the simulator with 30 cards and every card of the batch");

        var played = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        for (int seed = 1; seed <= games; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            Check(result.Finished, $"warlock smoke, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"warlock smoke, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  warlock smoke, {games} greedy games in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        return played;
    }
}
