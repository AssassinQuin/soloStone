using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 泰坦（Actions/TitanRules）的规则，一条一个场景；规则出处写在 TitanRules 的说明里，最后是记录重放、环境统计和冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TitanProof
{
    private const string Titan = "TTN_960";
    private const string Portal = "TTN_960t";
    private const string ToTheVoid = "TTN_960t2";
    private const string Inferno = "TTN_960t3";
    private const string LegionInvasion = "TTN_960t4";
    private const string Infernal = "TTN_960t5";
    private const string Imp = "TTN_960t6";
    private const string Wisp = "CS2_231";
    private const string Coin = "GAME_005";
    private const string WindfurySpell = "CS2_039";   // 风怒：2 费法术，使一个随从获得风怒（引擎自带的经典卡）
    private const string Brewmaster = "EX1_049";   // 年轻的酒仙：战吼把一个友方随从回手（引擎自己的回手路）
    private const string Hoarder = "EX1_096";   // 战利品贮藏者：亡语抽一张牌
    private const string Fireball = "CS2_029";   // 火球术：4 费法术（减费光环看得清 3 点；CS2_025 是奥术飞弹那类，查过卡表）
    private const string Geomancer = "CS2_142";   // 狗头人地卜师：+1 法术伤害的经典随从（ID 查过卡表；CS2_233 是刀瓣乱舞）
    private const string TotemGolem = "CORE_AT_052";   // 图腾魔像：过载（1）的随从（引擎自带行为）
    private const string EonarId = "TTN_903";
    private const string Growth = "TTN_903t";
    private const string Harvest = "TTN_903t2";
    private const string Flourish = "TTN_903t3";
    private const string Ancient = "TTN_903t4";
    private const string AmanThulId = "TTN_429";
    private const string Stars = "TTN_429t";
    private const string Strike = "TTN_429t2";
    private const string Heroes = "TTN_429t3";
    private const string GolgannethId = "TTN_800";
    private const string Oceans = "TTN_800t";
    private const string Skies = "TTN_800t2";
    private const string Wrath = "TTN_800t3";
    private const string YoggId = "YOG_516";
    private const string Reign = "YOG_516t";
    private const string Insanity = "YOG_516t2";
    private const string Swarm = "YOG_516t3";
    private const string Tendril = "YOG_514";
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    // 记录重放和冒烟共用的那副墙的 15 张牌（WallDeck 展开成 30 张）。
    private static readonly string[] RecordDeck = {
        Titan, "TIME_046", "TIME_060", "CATA_208", "JAIL_453", "CORE_SCH_605", "CATA_206",
        "DINO_435", "EDR_469", "CORE_NEW1_022", "CORE_ULD_723", "BE_193", "CORE_GIL_558", "TIME_045", "TIME_056",
    };

    [GroupProof("titan")]
    internal static void Run()
    {
        UsableTheTurnItIsPlayed();
        UsableTheTurnItIsSummoned();
        OneAbilityPerTurnInsteadOfAttacking();
        EachAbilityOnceThenItAttacks();
        Silence();
        PreventedFromAttacking();
        Copies();
        Windfury();
        Frozen();
        ReturnedToHand();
        ResurrectedFresh();
        NotASpell();
        PortalText();
        ToTheVoidText();
        InfernoText();
        LegionInvasionText();
        NothingWithoutAPortal();
        AfterAbilityHook();
        Eonar();
        AmanThul();
        Golganneth();
        Yogg();
        RecordAndReplay();
        MetaFileDecks();
        Smoke();
        SmokeE12b();
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private static Game NewGame() => MechanicProof.NewGame();

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    // 打出萨格拉斯（战吼会开传送门），法力顶满。返回场上的他。
    private static Minion PlaySargeras(Controller player)
    {
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Titan);
        MechanicProof.Play(player, MechanicProof.InHand(player, Titan));
        return Board(player, Titan);
    }

    // 打出 E12b 的一个泰坦（四个都没有战吼），法力顶满。返回场上的它。
    private static Minion PlayTitan(Controller player, string id)
    {
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, id);
        MechanicProof.Play(player, MechanicProof.InHand(player, id));
        return Board(player, id);
    }

    private static Minion Board(Controller player, string id) => player.BoardZone.FirstOrDefault(m => m.Card.Id == id);

    private static int Offers(Controller player, Minion titan) =>
        player.Options().Count(t => t.PlayerTaskType == PlayerTaskType.TITAN && t.Source.Id == titan.Id);

    private static PlayerTask[] Attacks(Controller player, Minion titan) =>
        MechanicProof.Finds(player, PlayerTaskType.MINION_ATTACK, titan);

    private static void Use(Controller player, Minion titan, string ability)
    {
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.TITAN
            && t.Source.Id == titan.Id && ((TitanTask)t).Ability.Id == ability);
        Check(task != null, "legal titan ability missing: " + ability);
        Check(player.Game.Process(task), "titan ability rejected: " + ability);
    }

    // 用一个要目标的技能；target 不在合法目标里就报错。
    private static void UseTarget(Controller player, Minion titan, string ability, ICharacter target)
    {
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.TITAN
            && t.Source.Id == titan.Id && ((TitanTask)t).Ability.Id == ability && t.Target?.Id == target.Id);
        Check(task != null, "legal targeted titan ability missing: " + ability + " on " + target.Card.Id);
        Check(player.Game.Process(task), "targeted titan ability rejected: " + ability);
    }

    // 技能此刻有没有被列出来（带不带目标）；要目标的技能照它的目标要求列。
    private static bool Offered(Controller player, Minion titan, string ability, ICharacter target = null) =>
        player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.TITAN
            && t.Source.Id == titan.Id && ((TitanTask)t).Ability.Id == ability && (target == null || t.Target?.Id == target.Id));

    // 过一整个回合（当前玩家结束、对手也结束），回到当前玩家的行动阶段。
    private static void PassTurn(Controller player)
    {
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(player.Opponent);
    }

    // 进场的回合就能用：打出来的（带着战吼开的传送门）。
    private static void UsableTheTurnItIsPlayed()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = PlaySargeras(player);
        Check(titan != null && titan.Zone.Type == Zone.PLAY, "Sargeras is in play after being played");
        Check(Board(player, Portal) != null, "his battlecry opened the Twisting Nether");
        Check(Offers(player, titan) == 3, $"three abilities are offered on the turn he entered play: {Offers(player, titan)}");
        Check(Attacks(player, titan).Length == 0, "no attack is offered while abilities remain");
    }

    // 进场的回合就能用：直接召唤的（没有战吼，也就没有传送门）。
    private static void UsableTheTurnItIsSummoned()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        Check(Offers(player, titan) == 3, $"a summoned titan offers its three abilities on the turn it entered play: {Offers(player, titan)}");
    }

    // 一回合一个，代替攻击：用过一个以后，这一回合既不给第二个技能也不给攻击；下一回合技能照给、攻击照旧不给。
    private static void OneAbilityPerTurnInsteadOfAttacking()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        Use(player, titan, ToTheVoid);
        Check(Offers(player, titan) == 0, "after using one ability, no second ability is offered that turn");
        Check(Attacks(player, titan).Length == 0, "and no attack is offered that turn either");
        PassTurn(player);
        Check(Offers(player, titan) == 2, $"the next turn the remaining two abilities are offered: {Offers(player, titan)}");
        Check(Attacks(player, titan).Length == 0, "attacks are still held the next turn while abilities remain");
    }

    // 每个技能一局一次；三个用完，那一回合不能攻击，之后照普通随从攻击。
    private static void EachAbilityOnceThenItAttacks()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        Use(player, titan, ToTheVoid);
        PassTurn(player);
        Check(Offers(player, titan) == 2, "the used ability is not offered again");
        Use(player, titan, Inferno);
        PassTurn(player);
        Check(Offers(player, titan) == 1, "two used, one left");
        Use(player, titan, LegionInvasion);
        Check(Offers(player, titan) == 0, "after the third, no ability is offered anymore");
        Check(Attacks(player, titan).Length == 0, "the turn the last ability was used, it cannot also attack");
        PassTurn(player);
        Check(Attacks(player, titan).Length > 0, "the turn after the third it attacks like an ordinary minion");
        Check(Offers(player, titan) == 0, "still no ability after that");
    }

    // 被沉默：技能没有了；没用过技能就被沉默的有召唤失调，用过之后的回合被沉默的马上能攻击。
    private static void Silence()
    {
        var game = NewGame();
        var player = game.Player1;
        var fresh = Summon(player, Titan);
        fresh.Silence();
        Check(Offers(player, fresh) == 0, "a silenced titan offers no abilities");
        Check(Attacks(player, fresh).Length == 0, "silenced before using any ability, it has summoning sickness");
        PassTurn(player);
        Check(Attacks(player, fresh).Length > 0, "the next turn the silenced titan attacks like an ordinary minion");

        var acting = Summon(player, Titan);
        Use(player, acting, ToTheVoid);
        acting.Silence();
        Check(Attacks(player, acting).Length == 0, "silenced on the turn it used an ability, it cannot also attack that turn");

        var later = Summon(player, Titan);
        Use(player, later, ToTheVoid);
        PassTurn(player);
        later.Silence();
        Check(Offers(player, later) == 0, "no abilities after a later-turn silence");
        Check(Attacks(player, later).Length > 0, "silenced on a later turn with abilities left, it attacks at once (no summoning sickness)");
    }

    // 冻结跳过它的下一次行动：技能和攻击都不给。
    private static void Frozen()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        titan.IsFrozen = true;
        Check(Offers(player, titan) == 0 && Attacks(player, titan).Length == 0, "a frozen titan is offered nothing");
        titan.IsFrozen = false;
        Check(Offers(player, titan) == 3, "unfrozen, its abilities are offered again");
    }

    // 被禁止攻击（烦人风扇那类）：技能也不能用（Wiki「Titans can't use their abilities if they are prevented from attacking, by
    // cards like Annoying Fan」）。2026-12-12 夜审查时补：机制文件原先引的是一句页面上没有的话，说的是相反的规则。
    private static void PreventedFromAttacking()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        titan.CantAttack = true;
        Check(Offers(player, titan) == 0, "a titan that is prevented from attacking is offered no ability");
        titan.CantAttack = false;
        Check(Offers(player, titan) == 3, "the ban lifted, its abilities are offered again");
    }

    // 复制：用过的记录照抄，复制进场那一回合还能动，只是少一个可选的技能（Wiki「When a Titan is copied, the state of its
    // abilities is preserved」「will still be able to act on that turn, it would just have one less ability available to choose from」）；
    // 全部用完的复制上场就能攻击（「it can attack immediately」）。复制走引擎自己的 SummonCopyTask（齐利亚斯孪生模块那条路）。
    private static void Copies()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        Use(player, titan, ToTheVoid);
        var copy = CopyOnBoard(player, titan);
        var offered = string.Join(",", AbilityIds(player, copy));
        Check(offered == Inferno + "," + LegionInvasion,
            $"a copy keeps the used state and can still act on the turn it entered play: offered {offered}");
        Use(player, copy, Inferno);
        Check(Attacks(player, copy).Length == 0, "that was the copy's action for that turn");
        PassTurn(player);
        Use(player, copy, LegionInvasion);
        Check(Attacks(player, copy).Length == 0, "the turn it used its last ability, the copy cannot also attack");
        Check(Offers(player, titan) == 2, "the source kept its own state: two abilities left");
        PassTurn(player);
        Check(Attacks(player, copy).Length > 0, "the next turn the copy attacks like an ordinary minion");

        var spent = CopyOnBoard(player, copy);
        Check(Offers(player, spent) == 0 && Attacks(player, spent).Length > 0,
            "a copy of a titan that has used everything attacks immediately on the turn it entered play");
        spent.Silence();
        Check(Attacks(player, spent).Length == 0,
            "silenced on the turn it entered play before it did anything, it has summoning sickness: the Charge is bundled with the Titan keyword");
    }

    // 风怒：一回合两个动作——两个技能，或者最后一个技能加一次攻击（Wiki「A Titan with Windfury can use two abilities, or use its
    // last ability and attack an enemy, in a single turn」）。风怒用引擎自带的经典法术 CS2_039 给。
    private static void Windfury()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, WindfurySpell);
        MechanicProof.Play(player, MechanicProof.InHand(player, WindfurySpell), titan);
        Check(titan.HasWindfury, "Windfury landed on the titan");
        Use(player, titan, ToTheVoid);
        Check(Offers(player, titan) == 2, "with Windfury a second ability is offered in the same turn");
        Use(player, titan, Inferno);
        Check(Offers(player, titan) == 0 && Attacks(player, titan).Length == 0,
            "two actions spent: neither a third ability nor an attack");
        PassTurn(player);
        Use(player, titan, LegionInvasion);
        Check(Attacks(player, titan).Length > 0, "with Windfury the last ability and an attack fit in one turn");
    }

    // 在场上复制 source（引擎自己的 SummonCopyTask，齐利亚斯孪生模块那条路），返回复制体。
    private static Minion CopyOnBoard(Controller player, Minion source)
    {
        var stack = new TaskStack();
        new SummonCopyTask(EntityType.SOURCE, addToStack: true).Process(player.Game, player, source, null, stack);
        return (Minion)stack.Playables[0];
    }

    // 这头泰坦此刻列出来的技能牌（卡牌 ID）。
    private static string[] AbilityIds(Controller player, Minion titan) =>
        player.Options().Where(t => t.PlayerTaskType == PlayerTaskType.TITAN && t.Source.Id == titan.Id)
            .Select(t => ((TitanTask)t).Ability.Id).ToArray();
    // 回手再打出，三个技能都回来（年轻的酒仙走引擎自己的回手路）。
    private static void ReturnedToHand()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = PlaySargeras(player);
        Use(player, titan, ToTheVoid);
        Check(Offers(player, titan) == 0, "the used ability is gone for this turn before returning him");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Brewmaster);
        MechanicProof.Play(player, MechanicProof.InHand(player, Brewmaster), titan);
        Check(titan.Zone.Type == Zone.HAND, $"returned to hand: {titan.Zone.Type}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, titan);
        Check(Offers(player, titan) == 3, $"replayed, all three abilities are back: {Offers(player, titan)}");
    }

    // 复活出来的那张是全新的：技能全回来（引擎里复活照卡面建新实体）。
    private static void ResurrectedFresh()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        Use(player, titan, ToTheVoid);
        PassTurn(player);
        Use(player, titan, Inferno);
        titan.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(titan.Zone.Type == Zone.GRAVEYARD, "he died");
        var reborn = Summon(player, Titan);
        Check(reborn.Id != titan.Id && Offers(player, reborn) == 3,
            $"the summoned copy has all three abilities again: {Offers(player, reborn)}");
    }

    // 技能不是法术：手写的「随从施放法术后」监听器不亮，从手里打的法术亮（监听器挂在一个不在场上的实体上，
    // 写法同 SpellburstProof 的压力板）。
    private static void NotASpell()
    {
        var game = NewGame();
        var player = game.Player1;
        int casts = 0;
        var watcher = Entity.FromCard(player, Cards.FromId(Wisp));
        var listener = new Trigger(TriggerType.AFTER_CAST) {
            SingleTask = new CustomTask((g, c, s, t, k) => { casts++; })
        }.Activate(watcher);
        var titan = Summon(player, Titan);
        Use(player, titan, ToTheVoid);
        Check(casts == 0, $"using a titan ability raises no after-cast event: {casts} casts seen");
        MechanicProof.SetHand(player, Coin);
        MechanicProof.Play(player, MechanicProof.InHand(player, Coin));
        Check(casts == 1, $"a spell really played from hand does: {casts} casts seen");
        listener?.Remove();
    }

    // 战吼开的传送门：0/1 不可选中的随从，只在它主人的回合结束召唤两个 3/2 小鬼。
    private static void PortalText()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = PlaySargeras(player);
        var portal = Board(player, Portal);
        Check(portal != null && portal.AttackDamage == 0 && portal.Health == 1 && portal.Untouchable,
            "the Twisting Nether is an untouchable 0/1 minion");
        MechanicProof.EndTurn(player);
        var imps = player.BoardZone.Where(m => m.Card.Id == Imp).ToArray();
        Check(imps.Length == 2 && imps.All(m => m.AttackDamage == 3 && m.Health == 2 && m.Card[GameTag.CARDRACE] == 15),
            $"at the end of its controller's turn the portal summoned two 3/2 Imps: {imps.Length} imps");
        MechanicProof.EndTurn(player.Opponent);
        Check(player.BoardZone.Count(m => m.Card.Id == Imp) == 2, "not at the opponent's turn end");
    }

    // 送入虚空！：两边的其他随从移出对局（不走死亡、不触发亡语），萨格拉斯和传送门留下。
    private static void ToTheVoidText()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var titan = PlaySargeras(player);
        MechanicProof.SetHand(opponent, Wisp);   // 对手手里的牌数要能对出来
        var ogre = Summon(player, MechanicProof.Ogre);
        var hoarder = Summon(opponent, "EX1_096");     // 战利品贮藏者：亡语抽一张牌
        int opponentDeck = opponent.DeckZone.Count;
        int opponentHand = opponent.HandZone.Count;
        Use(player, titan, ToTheVoid);
        Check(ogre.Zone.Type == Zone.SETASIDE && hoarder.Zone.Type == Zone.SETASIDE,
            $"the other minions left the game: ogre {ogre.Zone.Type}, hoarder {hoarder.Zone.Type}");
        Check(titan.Zone.Type == Zone.PLAY && Board(player, Portal) != null, "Sargeras and the portal stay");
        Check(opponent.DeckZone.Count == opponentDeck && opponent.HandZone.Count == opponentHand,
            "it is a removal from the game, not a destroy: the deathrattle drew nothing");
    }

    // 地狱火！：从传送门召唤两个 6/6 地狱火，之后回合结束的小鬼照旧。
    private static void InfernoText()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = PlaySargeras(player);
        Use(player, titan, Inferno);
        var infernals = player.BoardZone.Where(m => m.Card.Id == Infernal).ToArray();
        Check(infernals.Length == 2 && infernals.All(m => m.AttackDamage == 6 && m.Health == 6 && m.Card[GameTag.CARDRACE] == 15),
            $"Inferno! summoned two 6/6 Infernals from the Twisting Nether: {infernals.Length}");
        MechanicProof.EndTurn(player);
        Check(player.BoardZone.Count(m => m.Card.Id == Imp) == 2,
            "it does not replace the future Imps: the turn still ends with two Imps");
    }

    // 军团入侵！：已经在场的小鬼不加；之后从传送门出来的小鬼 3/4 嘲讽、地狱火 6/8 嘲讽（一回合一个技能，分三回合用）。
    private static void LegionInvasionText()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = PlaySargeras(player);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(player.Opponent);
        var plainImps = player.BoardZone.Where(m => m.Card.Id == Imp).Select(m => m.Id).ToArray();
        Check(plainImps.Length == 2, $"two Imps came with the first turn end: {plainImps.Length}");
        Use(player, titan, LegionInvasion);
        Check(player.BoardZone.Where(m => plainImps.Contains(m.Id)).All(m => m.Health == 2 && !m.HasTaunt),
            "a demon already in play is not buffed");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(player.Opponent);
        var imps = player.BoardZone.Where(m => m.Card.Id == Imp && !plainImps.Contains(m.Id)).ToArray();
        Check(imps.Length == 2 && imps.All(m => m.Health == 4 && m.HasTaunt),
            $"the Imps summoned after it are 3/4 with Taunt: {imps.Length} imps, "
            + string.Join("/", imps.Select(m => $"{m.AttackDamage}/{m.Health}{(m.HasTaunt ? "t" : "")}")));
        Check(player.BoardZone.Where(m => plainImps.Contains(m.Id)).All(m => m.Health == 2 && !m.HasTaunt),
            "the earlier Imps are still unbuffed");
        foreach (var imp in player.BoardZone.Where(m => plainImps.Contains(m.Id))) imp.Destroy();
        game.DeathProcessingAndAuraUpdate();   // 场上满了（7 个），给地狱火腾位置
        Use(player, titan, Inferno);
        var infernals = player.BoardZone.Where(m => m.Card.Id == Infernal).ToArray();
        Check(infernals.Length == 2 && infernals.All(m => m.Health == 8 && m.HasTaunt),
            "Infernals summoned from the Nether after it are 6/8 with Taunt");
    }

    // 没有友方传送门：技能照常能用、照常算用过，但没有效果（被召唤而不是被打出的萨格拉斯）。
    private static void NothingWithoutAPortal()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = Summon(player, Titan);
        var ogre = Summon(player, MechanicProof.Ogre);
        Use(player, titan, Inferno);
        Check(player.BoardZone.All(m => m.Card.Id != Infernal) && Offers(player, titan) == 0,
            "Inferno! summons nothing without a friendly portal and is still used up");
        PassTurn(player);
        Check(Offers(player, titan) == 2, "the next turn the other two are offered");
        Use(player, titan, LegionInvasion);
        PassTurn(player);
        Check(Offers(player, titan) == 1, "Legion Invasion! is also used up");
        Use(player, titan, ToTheVoid);
        Check(ogre.Zone.Type == Zone.PLAY && titan.Zone.Type == Zone.PLAY,
            "without a portal even To the Void! does nothing: the ogre stays");
    }

    // 「随从用了泰坦技能之后」（Actions/TitanRules 的 AFTER_TITAN_ABILITY 钩子）：每个技能结算完了才来，
    // 一局三次；三个技能用完，钩子没有东西可跑了。落位照重演记录：古树落在用了技能的泰坦右侧一格，
    // 把泰坦后面的随从往右挤，不去场右端（game-2026_12_11_08_46_21-07 第 38/50/53 步、
    // game-2026_12_08_18_56_32-13 第 53 步，六次都是「泰坦位 +1」；wiki 的 Eonar 页没写落位）。
    private static void AfterAbilityHook()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = PlayTitan(player, EonarId);
        // 场上先站一个随从（拿白板古树当桩），泰坦不在场右端。
        var parked = Summon(player, Ancient);
        Use(player, titan, Growth);
        Check(player.HandZone.Count == 10, $"Spontaneous Growth resolved first: the hand filled to {player.HandZone.Count}");
        var arrived = Board(player, Ancient);
        Check(arrived != null && arrived.ZonePosition == titan.ZonePosition + 1 && parked.ZonePosition == arrived.ZonePosition + 1,
            $"and the Timeless Ancient arrived right of the titan (slot {arrived?.ZonePosition}), pushing the parked minion right");
        Check(arrived != null && arrived[GameTag.TAUNT] == 1, "the arrived Ancient has Taunt");

        MechanicProof.Damage(game, player.Hero, 12);
        PassTurn(player);
        Use(player, titan, Harvest);
        Check(player.Hero.Health == player.Hero.BaseHealth,
            $"Bountiful Harvest resolved: the hero back to full health ({player.Hero.Health})");
        Check(player.BoardZone.Count(m => m.Card.Id == Ancient) == 3, "the second ability brought a second Ancient right of the titan again");
        arrived = player.BoardZone[titan.ZonePosition + 1];
        Check(arrived != null && arrived.Card.Id == Ancient, "the newest Ancient sits directly right of the titan, earlier ones pushed right");

        PassTurn(player);
        MechanicProof.Mana(player, 10, 7);
        Use(player, titan, Flourish);
        Check(player.RemainingMana == 10, $"Flourish resolved: all crystals back ({player.RemainingMana} left)");
        Check(player.BoardZone.Count(m => m.Card.Id == Ancient) == 4, "the third ability brought a third Ancient");
        arrived = player.BoardZone[titan.ZonePosition + 1];
        Check(arrived != null && arrived.Card.Id == Ancient, "and again the newest Ancient is right of the titan");
        Check(Offers(player, titan) == 0, "no ability is left to run the hook again");
        PassTurn(player);
        Check(player.BoardZone.Count(m => m.Card.Id == Ancient) == 4, "with no ability left, nothing more runs");
    }

    // 艾欧娜尔自己的三个技能，一条卡面一个场景。
    private static void Eonar()
    {
        // 自行生长：牌库只有 6 张小精灵——抽完牌库就停，不是抽到满，也不掉疲劳。
        var game = MechanicProof.NewGame(Enumerable.Repeat(Cards.FromId(Wisp), 6).ToList(),
            Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList());
        var player = game.Player1;
        var titan = PlayTitan(player, EonarId);
        int deckBefore = player.DeckZone.Count;
        Check(deckBefore < 10, $"the small deck ({deckBefore}) cannot fill the hand");
        Use(player, titan, Growth);
        Check(player.DeckZone.Count == 0 && player.HandZone.Count == deckBefore,
            $"an empty deck stops Spontaneous Growth: deck {player.DeckZone.Count}, hand {player.HandZone.Count} (deck was {deckBefore})");
        Check(player.Hero.Health == player.Hero.BaseHealth, "stopping at the empty deck costs no fatigue");
        Check(Board(player, Ancient) != null, "the after-effect still arrived after a partial draw");

        // 丰饶收获：把英雄回满。
        var game2 = NewGame();
        var player2 = game2.Player1;
        var titan2 = PlayTitan(player2, EonarId);
        MechanicProof.Damage(game2, player2.Hero, 15);
        PassTurn(player2);
        Use(player2, titan2, Harvest);
        Check(player2.Hero.Health == player2.Hero.BaseHealth, "Bountiful Harvest restored the hero to full health");

        // 繁茂似锦：法力结晶回满。
        PassTurn(player2);
        MechanicProof.Mana(player2, 10, 6);
        Use(player2, titan2, Flourish);
        Check(player2.RemainingMana == 10, $"Flourish refreshed the mana crystals: {player2.RemainingMana} left");

        // 满场：古树召不出来（SummonTask 自己停），技能照常算用过。
        var game3 = NewGame();
        var player3 = game3.Player1;
        var titan3 = PlayTitan(player3, EonarId);
        while (player3.BoardZone.Count < 7) Summon(player3, Wisp);
        PassTurn(player3);
        Use(player3, titan3, Harvest);
        Check(player3.BoardZone.Count(m => m.Card.Id == Ancient) == 0, "a full board summons no Timeless Ancient");
        Check(Offers(player3, titan3) == 0, "the ability is still spent without room for the after-effect");
    }

    // 阿曼苏尔自己的三个技能和「随从用了泰坦技能之后」的发现。
    private static void AmanThul()
    {
        // 塑造星辰：友方随从的复制 +2/+2（引擎自己的复制路径，+2/+2 是上游的 TTN_429e 附魔）；
        // 随后「随从用了泰坦技能之后」发现一张传说随从（池子里有几张算几张，大小在这里打印）。
        var game = NewGame();
        var player = game.Player1;
        var titan = PlayTitan(player, AmanThulId);
        var wisp = Summon(player, Wisp);
        UseTarget(player, titan, Stars, wisp);
        var copies = player.BoardZone.Where(m => m.Card.Id == Wisp && m.Id != wisp.Id).ToArray();
        Check(copies.Length == 1 && copies[0].AttackDamage == 3 && copies[0].Health == 3,
            $"Shape the Stars summoned a copy with +2/+2: {copies.Length} at "
            + string.Join("/", copies.Select(c => $"{c.AttackDamage}/{c.Health}")));
        int offers = MechanicProof.PendingOptions(game, player);
        Check(offers == 3, $"the after-ability discover offers its three legendaries: {offers}");
        var discovered = MechanicProof.Answer(game, player);
        Check(discovered.Card.Rarity == Rarity.LEGENDARY && discovered.Zone.Type == Zone.HAND,
            "the after-effect discovered a legendary minion into the hand");
        // 池子的大小按发现任务的口径数一遍（3 是一次给出的选项数，不是池子的大小——审查时补印）。
        int legendaryPool = Cards.RandomPool(game, PoolDestination.Hand, titan).All
            .Count(p => p.Type == CardType.MINION && p.Rarity == Rarity.LEGENDARY);
        Console.WriteLine($"  aman'thul: the discover offered {offers} cards; the pool of legendary minions by the task's criteria holds {legendaryPool}");

        // 「选择一个非泰坦随从」：泰坦不是合法目标——阿曼苏尔自己、场上另一头泰坦（萨格拉斯）都不列，小精灵列
        // （2026-12-12 夜审查时改：原先把泰坦自己列成目标、选了没效果，还把它记成了读法）。
        var game2 = NewGame();
        var player2 = game2.Player1;
        var titan2 = PlayTitan(player2, AmanThulId);
        var otherTitan2 = Summon(player2, Titan);
        var wisp2 = Summon(player2, Wisp);
        Check(!Offered(player2, titan2, Stars, titan2) && !Offered(player2, titan2, Stars, otherTitan2),
            "Shape the Stars lists no Titan as a target: neither Aman'Thul himself nor another Titan");
        Check(Offered(player2, titan2, Stars, wisp2), "an ordinary minion is a target of Shape the Stars");
        

        // game-2026_12_22_19_05_07-03 第 42 步只剩 REV_238，选完一个目标就进入传说发现。
        var game3 = NewGame();
        var player3 = game3.Player1;
        var opponent3 = game3.Player2;
        var titan3 = PlayTitan(player3, AmanThulId);
        Check(!Offered(player3, titan3, Strike), "Strike requires an enemy minion");
        var single = Summon(opponent3, Wisp);
        Check(Offered(player3, titan3, Strike, single), "Strike can remove the only enemy minion");
        single.CantBeTargetedBySpells = true;
        Check(Offered(player3, titan3, Strike, single), "a titan ability can target an elusive enemy");
        var second = Summon(opponent3, Wisp);
        Check(Offered(player3, titan3, Strike), "with two enemy minions it is offered");
        second.Destroy();
        game3.DeathProcessingAndAuraUpdate();
        UseTarget(player3, titan3, Strike, single);
        Check(opponent3.BoardZone.Count == 0 && MechanicProof.PendingOptions(game3, player3) == 3,
            "a single enemy is removed and legendary discover follows immediately");

        // game-2026_12_21_21_06_05-11 第 49 步有两个敌方随从，随后依次为 TARGET、TARGET、GENERAL。
        var game4 = NewGame();
        var player4 = game4.Player1;
        var opponent4 = game4.Player2;
        var titan4 = PlayTitan(player4, AmanThulId);
        var hoarder = Summon(opponent4, Hoarder);
        var victim = Summon(opponent4, Wisp);
        int opponentDeck = opponent4.DeckZone.Count;
        UseTarget(player4, titan4, Strike, hoarder);
        Check(hoarder.Zone.Type == Zone.SETASIDE && hoarder[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
            $"the targeted minion is removed from the game, not destroyed: {hoarder.Zone.Type}");
        Check(opponent4.DeckZone.Count == opponentDeck, "the Loot Hoarder's deathrattle drew nothing");
        Check(MechanicProof.PendingOptions(game4, player4) == 1 && victim.Zone.Type == Zone.PLAY,
            "the final enemy is an explicit second target before discover");
        MechanicProof.Answer(game4, player4, candidate => candidate.Id == victim.Id);
        Check(victim.Zone.Type == Zone.SETASIDE && victim[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
            "the chosen second enemy was also removed");
        Check(titan4.Zone.Type == Zone.PLAY, "Aman'Thul himself stays");
        Check(MechanicProof.PendingOptions(game4, player4) == 3,
            $"the after-effect discover is the only pending choice: {MechanicProof.PendingOptions(game4, player4)} offers");
        var legendary = MechanicProof.Answer(game4, player4);
        Check(legendary.Card.Rarity == Rarity.LEGENDARY, "and it offered legendaries");

        var twins = NewGame();
        var caster = PlayTitan(twins.Player1, AmanThulId);
        var first = Summon(twins.Player2, Wisp);
        var keep = Summon(twins.Player2, Wisp);
        var remove = Summon(twins.Player2, Wisp);
        UseTarget(twins.Player1, caster, Strike, first);
        Check(MechanicProof.PendingOptions(twins, twins.Player1) == 2, "identical targets keep distinct identities");
        var copy = twins.CloneExact();
        MechanicProof.Answer(copy, copy.Player1, candidate => candidate.Id == remove.Id);
        Check(copy.Player2.BoardZone.Single().Id == keep.Id && twins.Player2.BoardZone.Count == 2,
            "the copied choice removes only the selected twin in its own game");
        Check(MechanicProof.PendingOptions(copy, copy.Player1) == 3, "discover follows the copied choice");

        // 英雄视界：一个随机的 6 费随从，带嘲讽和生命偷取；池子大小在这里打印。
        var game5 = NewGame();
        var player5 = game5.Player1;
        var titan5 = PlayTitan(player5, AmanThulId);
        int summonPool = Cards.RandomPool(game5, PoolDestination.Summon, titan5).MinionsOfCost(6).Count;
        Use(player5, titan5, Heroes);
        var arrived = player5.BoardZone.Where(m => m.Card.Id != AmanThulId).ToArray();
        Check(arrived.Length == 1 && arrived[0].Card.Cost == 6 && arrived[0].HasTaunt && arrived[0].HasLifeSteal,
            $"Vision of Heroes summoned a 6-Cost minion with Taunt and Lifesteal: "
            + string.Join("/", arrived.Select(m => $"{m.Card.Id} {m.AttackDamage}/{m.Health}"
                + $"{(m.HasTaunt ? " taunt" : "")}{(m.HasLifeSteal ? " lifesteal" : "")}")));
        Console.WriteLine($"  aman'thul: the 6-Cost summon pool holds {summonPool} minions");

        // 满场：6 费随从召不出来（SummonTask 自己停）。
        var game6 = NewGame();
        var player6 = game6.Player1;
        var titan6 = PlayTitan(player6, AmanThulId);
        while (player6.BoardZone.Count < 7) Summon(player6, Wisp);
        int board6 = player6.BoardZone.Count;
        Use(player6, titan6, Heroes);
        Check(player6.BoardZone.Count == board6, "a full board summons no 6-Cost minion");
    }

    // 高戈奈斯：减费光环、三个技能，和「技能是随从的动作」的三条伤害规则。
    private static void Golganneth()
    {
        var game = NewGame();
        var player = game.Player1;
        var titan = PlayTitan(player, GolgannethId);

        // 光环：在场的这个回合，第一张法术少 3，打过一张之后照旧；下个回合第一张又少 3；打了第一张之后再抽到
        // 手里的法术照旧；他不在场时什么都不变。（SetHand 只换手牌、不跑光环更新，断言前要手动结一次。）
        MechanicProof.SetHand(player, Fireball, Fireball);
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.All(p => p.Cost == 1),
            $"the first spells of the turn cost 3 less: {string.Join(", ", player.HandZone.Select(p => p.Cost))}");
        MechanicProof.Play(player, player.HandZone.First(), player.Opponent.Hero);
        Check(MechanicProof.InHand(player, Fireball).Cost == 4, "the second spell of the turn costs its printed cost");
        LeagueCardsProof.PutOnTop(player, Fireball);
        var drawn = Generic.Draw(player, player.DeckZone.First(p => p.Card.Id == Fireball));
        Check(drawn.Zone == player.HandZone && drawn.Cost == 4,
            $"a spell drawn after the first cast costs its printed cost too: {drawn.Cost}");
        PassTurn(player);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Fireball);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Fireball).Cost == 1, "the next turn the first spell is 3 less again");
        titan.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Fireball).Cost == 4, "with him not in play, nothing is discounted");

        // 狂海怒涛：所有敌人 3 点（不受法术伤害加成——场上有一个 +1 法术伤害的随从也只打 3），所有友方角色回 6。
        var game2 = NewGame();
        var player2 = game2.Player1;
        var opponent2 = game2.Player2;
        var titan2 = PlayTitan(player2, GolgannethId);
        Summon(player2, Geomancer);
        var enemyOgre = Summon(opponent2, MechanicProof.Ogre);
        var friendlyOgre = Summon(player2, MechanicProof.Ogre);
        MechanicProof.Damage(game2, enemyOgre, 2);
        MechanicProof.Damage(game2, friendlyOgre, 5);
        MechanicProof.Damage(game2, player2.Hero, 10);
        MechanicProof.Damage(game2, opponent2.Hero, 10);
        Use(player2, titan2, Oceans);
        Check(enemyOgre.Zone.Type != Zone.GRAVEYARD && enemyOgre.Health == 2,
            $"Roaring Oceans dealt exactly 3 with a +1 spell damage minion up: the ogre is at {enemyOgre.Health}/7");
        Check(friendlyOgre.Health == 7, $"friendly minions healed 6: the ogre is back to {friendlyOgre.Health}");
        Check(player2.Hero.Health == player2.Hero.BaseHealth - 4 && opponent2.Hero.Health == 17,
            $"friendly hero healed 6 (now {player2.Hero.Health}), enemy hero damaged 3 (now {opponent2.Hero.Health})");

        // 天空之王：20 点打「另一个随从」——高戈奈斯自己不是合法目标，不列（2026-12-12 夜审查时改，同塑造星辰）；
        // 打别的随从就是 20 点。
        var game3 = NewGame();
        var player3 = game3.Player1;
        var titan3 = PlayTitan(player3, GolgannethId);
        var wisp3 = Summon(player3, Wisp);
        Check(!Offered(player3, titan3, Skies, titan3), "Lord of Skies lists no Golganneth himself: it reads 'another minion'");
        Check(Offered(player3, titan3, Skies, wisp3), "another minion is a target of Lord of Skies");

        var game3b = NewGame();
        var player3b = game3b.Player1;
        var opponent3b = game3b.Player2;
        var titan3b = PlayTitan(player3b, GolgannethId);
        var target3b = Summon(opponent3b, MechanicProof.Ogre);
        Check(Offered(player3b, titan3b, Skies, target3b), "Lord of Skies is offered on an enemy minion");
        UseTarget(player3b, titan3b, Skies, target3b);
        Check(target3b.Zone.Type == Zone.GRAVEYARD, "Lord of Skies dealt 20 damage: the 6/7 died");

        // 技能是随从的动作（Wiki「Titan abilities are instead considered actions of the minion」）：
        // 生命偷取、剧毒、潜行三条各钉一个场景，关键字直接写在召唤出来的泰坦身上。
        var game4 = NewGame();
        var player4 = game4.Player1;
        var opponent4 = game4.Player2;
        var titan4 = PlayTitan(player4, GolgannethId);
        titan4[GameTag.LIFESTEAL] = 1;
        var victim4 = Summon(opponent4, MechanicProof.Ogre);
        MechanicProof.Damage(game4, player4.Hero, 25);
        UseTarget(player4, titan4, Skies, victim4);
        Check(player4.Hero.Health == 25,
            $"with Lifesteal the 20 damage healed his own hero: {player4.Hero.Health}");

        var game5 = NewGame();
        var player5 = game5.Player1;
        var titan5 = PlayTitan(player5, GolgannethId);
        titan5[GameTag.POISONOUS] = 1;
        var armored = Summon(player5, MechanicProof.Ogre);
        armored.BaseHealth += 20;   // 6/27：20 点伤害本来打不死，剧毒一到就死
        game5.DeathProcessingAndAuraUpdate();
        Check(armored.Health == 27, $"the ogre was raised to {armored.Health} health for the test");
        UseTarget(player5, titan5, Skies, armored);
        Check(armored.Zone.Type == Zone.GRAVEYARD, "with Poisonous the 20 damage destroys even a 6/27");

        var game6 = NewGame();
        var player6 = game6.Player1;
        var titan6 = PlayTitan(player6, GolgannethId);
        titan6.HasStealth = true;
        var victim6 = Summon(player6.Opponent, MechanicProof.Ogre);
        UseTarget(player6, titan6, Skies, victim6);
        Check(!titan6.HasStealth, "an ability that deals damage breaks Stealth");
        titan6.HasStealth = true;
        PassTurn(player6);
        Use(player6, titan6, Wrath);
        Check(titan6.HasStealth, "an ability that deals no damage leaves the Stealth on");

        // 沙加恩之怒：抽牌库里前三张过载牌；没有过载牌就一张也不抽。
        var game7 = NewGame();
        var player7 = game7.Player1;
        var titan7 = PlayTitan(player7, GolgannethId);
        int hand7 = player7.HandZone.Count;
        Use(player7, titan7, Wrath);
        Check(player7.HandZone.Count == hand7, "a deck without Overload cards draws nothing");

        var game8 = NewGame();
        var player8 = game8.Player1;
        var titan8 = PlayTitan(player8, GolgannethId);
        // 队尾往上放：牌顶两张图腾魔像（过载牌），再往下一张战利品贮藏者——只抽过载牌，两张就停。
        LeagueCardsProof.PutOnTop(player8, Hoarder, TotemGolem, TotemGolem);
        int hand8 = player8.HandZone.Count;
        Use(player8, titan8, Wrath);
        var drawnCards = player8.HandZone.Skip(hand8).ToArray();
        Check(drawnCards.Length == 2 && drawnCards.All(p => p.Card.Id == TotemGolem),
            $"Shargahn's Wrath drew the first two Overload cards and stopped: {string.Join(", ", drawnCards.Select(p => p.Card.Id))}");
    }

    // 尤格-萨隆：「随从用了泰坦技能之后」的两个随机法术，和三个技能。
    private static void Yogg()
    {
        // 混沌统治：拿一个敌方随从的控制权（引擎自己的控制路径；随后的两个随机法术是这边的施放，
        // 打的是对面——被拿过来的随从在钩子里挨到冷箭的机会很小，万一换池后中招，断言的话术会指出来）。
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var titan = PlayTitan(player, YoggId);
        var stolen = Summon(opponent, MechanicProof.Ogre);
        UseTarget(player, titan, Reign, stolen);
        Check(stolen.Controller == player && stolen.Zone.Type == Zone.PLAY && stolen.Zone == player.BoardZone,
            "Reign of Chaos took the enemy minion's control");
        PassTurn(player);   // 一回合一个技能：下一个在下一回合用
        // Reign 的「用完技能之后施放两个随机法术」的随机链，池子变大（2026-12-19 VAC_533 入池）之后
        // 可能抽到回手类法术把尤格-萨隆收回手：在手就再打出来，技能照旧逐个用。
        if (titan.Zone.Type == Zone.HAND)
        {
            MechanicProof.Mana(player, 10);
            MechanicProof.Play(player, MechanicProof.InHand(player, YoggId));
            titan = Board(player, YoggId);
            Check(titan != null, "the replayed Yogg is back on the board");
        }

        // 「随从用了泰坦技能之后」：施放两个随机法术——本局随机池里挑有行为的法术自选目标，法术自己挂起的选择
        // 它自己答掉（随机施放任务里挡着「必须带目标却没有合法目标」的那类）。随机池很大，施放记录数得清
        // 「至少放了两个」；连锁的法术只会更多。池子的大小打印在下面。
        int castsBefore = player.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == player.Id);
        // Reign 的随机链可能冻住尤格-萨隆自己（2026-12-21：三张新法术进随机施放池后种子序列位移，抽中了
        // 池里既有的冰冻法术——PITFALLS 里「随机池断言」的同一类中招）。冻住不是这一段的断言对象，先解开
        // 再验技能（同上面收回手再打出来的思路：清掉随机链的干扰，验的才是技能本身）。
        titan.IsFrozen = false;
        Use(player, titan, Insanity);
        int castsAfter = player.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == player.Id);
        Check(castsAfter >= castsBefore + 2,
            $"the after-effect cast random spells: {castsBefore} -> {castsAfter} casts recorded");
        Console.WriteLine($"  yogg: the random spell pool holds {SpellPool(game)} implemented spells; {castsBefore} -> {castsAfter} casts");

        // 诱引狂乱：对手的每个随从攻击我这边的一个随机随从；被强制的泰坦照普通随从打这一架，不花它的动作数
        // （Wiki「A Titan that is forced to attack will perform minion combat」「A forced attack does not … consume
        // its action for the turn」——引擎的强制攻击路径本来就这样记）。
        var game2 = NewGame();
        var player2 = game2.Player1;
        var opponent2 = game2.Player2;
        var titan2 = PlayTitan(player2, YoggId);
        Summon(player2, Wisp);
        Summon(player2, Wisp);
        var enemyTitan = Summon(opponent2, Titan);   // 对手也上一个泰坦（直接召唤：被强制攻击时照随从打架）
        var enemyWisp = Summon(opponent2, Wisp);
        Use(player2, titan2, Insanity);
        // 强制攻击不花动作数由 NumAttacksThisTurn==0 钉住。泰坦进场不记失调（2026-12-20 重演批的修正：
        // 记录 19_43_12-26 第 76 步——抉择召唤上场的泰坦 TTN_330 零售账里醒着，技能照常能用，攻击被
        // 「技能没用完」挡住），所以「不把失调醒过来」这半挪到仍是失调的对手 wisp 上（Wisp 是普通随从，
        // 对手回合召唤的照旧失调；真攻击会花掉动作数并把随从置成用过攻击）。
        Check(enemyTitan.NumAttacksThisTurn == 0,
            "a forced attack consumes none of the forced Titan's action budget");
        Check(enemyWisp.NumAttacksThisTurn == 0 && enemyWisp.IsExhausted,
            "every enemy minion attacked: the wisp too, and a forced attack does not wake a summoning-sick minion");
        Check(player2.BoardZone.Interactable.Count(m => m.Card.Id == Wisp || m.Card.Id == YoggId) < 3,
            "the forced attacks landed on my side: the attackers rolled my defenders and took losses");

        // 对手没有随从：什么都不发生。
        var game3 = NewGame();
        var player3 = game3.Player1;
        var titan3 = PlayTitan(player3, YoggId);
        Use(player3, titan3, Insanity);
        Check(player3.Hero.Health == player3.Hero.BaseHealth, "no enemy minion, no forced attack");

        // 触须攒聚：1/1 混乱触须填满手牌（触须自己的战吼在上游行为里，打出去的时候施放随机法术）。
        var game4 = NewGame();
        var player4 = game4.Player1;
        var titan4 = PlayTitan(player4, YoggId);
        Use(player4, titan4, Swarm);
        var tendrils = player4.HandZone.Where(p => p.Card.Id == Tendril).ToArray();
        Check(player4.HandZone.Count == 10 && tendrils.Length >= 9,
            $"Tentacle Swarm filled the hand with Chaotic Tendrils: {tendrils.Length} tendrils in a hand of {player4.HandZone.Count}");
        // 触须按卡面是 1/1（卡牌的数值在 card-YOG_516 里钉，这里钉实体的读数）。钩子的两个随机法术可能往手里塞
        // +1/+1（这一局就抽到过放出野兽 JAIL_387），手上的触须不作死的数值断言。
        var freshTendril = Summon(player4, Tendril);
        Check(freshTendril.AttackDamage == 1 && freshTendril.Health == 1, "a Chaotic Tendril is a 1/1 minion");
        // 打出一条触须：战吼施放一个随机 1 费法术（它的战吼在上游 ChaoticTendril 里）。
        int castsBefore4 = player4.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == player4.Id);
        MechanicProof.Mana(player4, 10);
        MechanicProof.Play(player4, tendrils[0]);
        int castsAfter4 = player4.Game.HistoryFacts.Query.Casts().Count(f => f.ControllerId == player4.Id);
        Check(castsAfter4 >= castsBefore4 + 1,
            $"playing a tendril casts a random spell from its battlecry: {castsBefore4} -> {castsAfter4} casts");

        // 满手：触须攒聚一张也放不进来。
        var game5 = NewGame();
        var player5 = game5.Player1;
        var titan5 = PlayTitan(player5, YoggId);
        while (player5.HandZone.Count < 10) Generic.AddHandPhase(player5, Entity.FromCard(player5, Cards.FromId(Wisp)));
        Check(player5.HandZone.Count == 10, $"the hand is full: {player5.HandZone.Count}");
        Use(player5, titan5, Swarm);
        Check(player5.HandZone.Count(p => p.Card.Id == Tendril) == 0, "a full hand takes no tendrils");
    }

    // 本局随机池里有行为的法术张数。
    private static int SpellPool(Game game) => Cards.RandomPool(game, PoolDestination.Other, null).All
        .Count(p => p.Type == CardType.SPELL && p.Implemented);

    // 记录重放：带泰坦技能的一局写成记录，重演到同一个终局；技能步靠 pick 认出是哪一个。
    private static void RecordAndReplay()
    {
        var deck = WallDeck();
        int titanSteps = 0, titanGames = 0;
        for (int i = 0; i < 4; i++)
        {
            var spec = new GameSpec(deck, deck, 301 + i, i % 2 + 1) { Shuffled = false };
            var result = RecordedGame.Play(spec, new TitanFirstPolicy(Policies.Create("greedy", 311 + i * 2)),
                new TitanFirstPolicy(Policies.Create("greedy", 312 + i * 2)), out var record);
            Check(result.Finished, $"titan record game {i + 1} did not finish: {result.Error}");
            int uses = record.Steps.Count(s => s.Kind == "option" && s.Source?.Card == Titan && s.Pick != null);
            int plays = record.Steps.Count(s => s.Kind == "option" && s.Source?.Card == Titan && s.Pick == null && s.Block == "PLAY");
            if (uses > 0) titanGames++;
            titanSteps += uses;
            foreach (var step in record.Steps.Where(s => s.Source?.Card == Titan && s.Pick != null))
                Check(SargerasTheDestroyer.ToTheVoid == step.PickedCard || SargerasTheDestroyer.Inferno == step.PickedCard
                    || SargerasTheDestroyer.LegionInvasion == step.PickedCard,
                    "the recorded pick names one of the three abilities: " + step.PickedCard);
            var report = ReplayPlayer.Replay(record, verbose: false);
            Check(report.FullyMatched, $"titan record game {i + 1} replay mismatch: {report}: {string.Join("; ", report.Details.Take(3))}");
            Check(report.LegalFindings.Count == 0, $"titan record game {i + 1} legal mismatch: {report.LegalFindings.FirstOrDefault()}");
            Console.WriteLine($"  titan record game {i + 1} (seed {301 + i}): {record.Steps.Count} steps, turn {result.Turns},"
                + $" heroes {result.Hero1Health}/{result.Hero2Health}, {plays} Sargeras plays, {uses} titan abilities,"
                + $" winner {result.Winner}, replayed {report.StepsMatched}/{report.StepsCompared} steps matched");
        }
        Check(titanGames >= 2, $"the recorded games exercised titan abilities: {titanGames} games, {titanSteps} uses");
    }

    // 记录重放那一局用的策略：先用泰坦技能、其次打出萨格拉斯，其余交给套着的那个策略。
    private sealed class TitanFirstPolicy : IPolicy
    {
        private readonly IPolicy _inner;
        public TitanFirstPolicy(IPolicy inner) => _inner = inner;
        public string Name => "titan-first " + _inner.Name;
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            var ability = legal.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.TITAN);
            if (ability != null) return ability;
            var play = legal.FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card?.Id == Titan);
            if (play != null) return play;
            return _inner.Choose(game, player, legal);
        }
    }

    // 环境统计里带他的牌表都能开起来。
    private static void MetaFileDecks()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile))
            .Where(d => d.Cards.Any(c => c.Id == Titan)).ToList();
        Check(decks.Count > 0, $"the meta file has deck lists with Sargeras: {decks.Count}");
        foreach (var deck in decks)
        {
            var game = Runner.NewGame(new GameSpec(deck, deck, Seed: 1));
            Check(game.Player1.Hero.Health > 0 && game.Player2.Hero.Health > 0, "the deck list loads: " + deck.Id);
        }
        Console.WriteLine($"  meta file: {decks.Count} deck lists with Sargeras, all load");
    }

    // 冒烟：环境统计里带他的 16 副牌表全都带英雄牌（ Marin 那类），换完英雄的英雄技能多数还没实现，打出就崩，
    // 没有一副能当冒烟牌表；用记录重放那副牧师高墙镜像代替（两张萨格拉斯都在起手），纯贪心打 8 局，
    // 局局要打完、萨格拉斯要用技能。缺口记在第 2 节。
    private static void Smoke()
    {
        int uses = 0, plays = 0;
        var run = MechanicProof.SmokeList("titan", WallDeck(), (game, task, r) => {
            if (task.PlayerTaskType == PlayerTaskType.TITAN) uses++;
            if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card?.Id == Titan) plays++;
        }, seeds: 8);
        Check(plays > 0, "Sargeras was played in the mirror games");
        Check(uses > 0, $"Sargeras used a titan ability in the mirror games: {uses} uses");
        Console.WriteLine($"  titan smoke: {plays} Sargeras plays and {uses} ability uses in 8 greedy games");
    }

    // 冒烟：E12b 的四个泰坦，一个一个用 E12a 那副墙的 14 张墙镜子打 8 局贪心（两张泰坦都在起手——它们的
    // dbfId 是全牌库最小，没有直伤，对局拖得到费用）。局局要打完、泰坦要打出、技能要用过。
    private static void SmokeE12b()
    {
        var walls = RecordDeck.Where(id => id != Titan).ToArray();
        foreach (string id in new[] { EonarId, AmanThulId, GolgannethId, YoggId })
        {
            int plays = 0, uses = 0;
            MechanicProof.Smoke($"titan-{id}", new[] { id }.Concat(walls).ToArray(), (game, task, r) => {
                if (task.PlayerTaskType == PlayerTaskType.TITAN) uses++;
                if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card?.Id == id) plays++;
            }, seeds: 8);
            Check(plays > 0, $"{id} was played in the mirror games");
            Check(uses > 0, $"{id} used a titan ability in the mirror games: {uses} uses");
            Console.WriteLine($"  titan-{id} smoke: {plays} plays and {uses} ability uses in 8 greedy games");
        }
    }

    // 记录重放和冒烟共用的那副墙：牧师、编号都排在萨格拉斯后面（DeckList 按编号升序摆牌库，编号最小的先进起手），
    // 全是引擎自带的高血低攻嘲讽墙，没有直伤，对局拖得过 9 费，两张萨格拉斯都在起手。
    private static DeckList WallDeck()
    {
        var counts = new Dictionary<int, int>();
        foreach (string id in RecordDeck) counts[Cards.FromId(id).AssetId] = counts.GetValueOrDefault(Cards.FromId(id).AssetId) + 2;
        var code = SabberStoneCore.Config.DeckSerializer.Serialize(new SabberStoneCore.Config.Deck {
            HeroDbfId = Cards.FromId("HERO_09").AssetId, CardDbfIds = counts, Format = FormatType.FT_WILD }, false);
        return DeckList.FromCode(code, "titan-wall", "titan wall");
    }
}
