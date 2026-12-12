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
        RecordAndReplay();
        MetaFileDecks();
        Smoke();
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
