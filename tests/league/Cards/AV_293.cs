using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 空军指挥官穆维里克（AV_293，引擎文件 Sets/League/AV_293.cs）：4 费 2/5 突袭的德鲁伊传说随从，
// 「突袭。你的随从拥有"荣誉消灭：召唤一只2/2并具有突袭的双足飞龙。"」。实体级光荣杀授予（E34）的一组断言：
// 光环把关键词标签挂到每个友方随从（含他自己）、正好打死召出 2/2 突袭双足飞龙、过度击杀和不在自己回合不触发、
// 被授予者被沉默光环重挂（wiki Silence 页的裁定）、沉默或死了授予者就断、卡表数值、冒烟。
// 授予机制的机制场景（打伤害入队那一侧）在 HonorableKillProof（奥术爆裂）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WingCommanderMulverickProof
{
    private const string Id = "AV_293", Grant = "AV_293e", Wyvern = "AV_293t";

    [GroupProof("card-AV_293")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Grant, Wyvern);
        Numbers();
        AuraMarksTheFriendlyBoard();
        GrantSummonsTheWyvern();
        OverkillAndOffTurnDoNotTrigger();
        SilencingTheGranteeKeepsTheGrant();
        SilencingTheGrantorStopsIt();
        DeadGrantorStopsIt();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.DRUID && card.Rarity == Rarity.LEGENDARY && card[GameTag.RUSH] == 1,
            $"Wing Commander Mulverick is a 4 mana 2/5 Druid legend with Rush: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, rush {card[GameTag.RUSH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "\"").Replace("\n", ""), @"\s+", " ");
        Check(text.Contains("Your minions have") && text.Contains("Honorable Kill:") && text.Contains("2/2 Wyvern with Rush"),
            $"his text: {text}");
        var grant = Cards.FromId(Grant);
        Check(grant[GameTag.HONORABLE_KILL] == 1, $"Air Strike (the enchantment) carries Honorable Kill in its row: {grant[GameTag.HONORABLE_KILL]}");
        var wyvern = Cards.FromId(Wyvern);
        Check(wyvern.Type == CardType.MINION && wyvern.Cost == 2 && wyvern[GameTag.ATK] == 2 && wyvern[GameTag.HEALTH] == 2
            && wyvern[GameTag.RUSH] == 1,
            $"Strike Wyvern is a 2 mana 2/2 with Rush: {wyvern.Cost} mana, {wyvern[GameTag.ATK]}/{wyvern[GameTag.HEALTH]}, rush {wyvern[GameTag.RUSH]}");
    }

    // 光环开着：每个友方随从（穆维里克自己也算）带 HONORABLE_KILL 标签，敌方的没有。
    private static void AuraMarksTheFriendlyBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mulverick = LeagueCardsProof.Summon(player, Id);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var enemy = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        Check(mulverick[GameTag.HONORABLE_KILL] == 1 && wisp[GameTag.HONORABLE_KILL] == 1,
            $"the aura marks every friendly minion, Mulverick included: {mulverick[GameTag.HONORABLE_KILL]}, {wisp[GameTag.HONORABLE_KILL]}");
        Check(enemy[GameTag.HONORABLE_KILL] != 1, "the enemy minion carries no granted Honorable Kill");
    }

    // 我方 1 攻的小精灵正好打死 1 血的敌方小精灵：授予的荣誉消灭召出 2/2 突袭双足飞龙。
    private static void GrantSummonsTheWyvern()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, wisp, prey)), "the wisp attacks the 1 Health minion");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD, "the exact hit killed the prey");
        var wyvern = player.BoardZone.FirstOrDefault(m => m.Card.Id == Wyvern);
        Check(wyvern != null && wyvern.AttackDamage == 2 && wyvern.Health == 2 && wyvern[GameTag.RUSH] == 1,
            $"the granted Honorable Kill summons a 2/2 Strike Wyvern with Rush: {player.BoardZone.Count} minions on the board");
    }

    // 过度击杀不触发、不在我方回合的正好打死也不触发（Honorable Kill 页的备注与导语）。
    private static void OverkillAndOffTurnDoNotTrigger()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, ogre, prey)), "the ogre attacks for 6 into 1 Health");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD && player.BoardZone.All(m => m.Card.Id != Wyvern),
            $"an overkill summons nothing: {player.BoardZone.Count} minions");

        // 对方的回合：我方随从正好打死（伤害从我的随从发出），不触发。
        MechanicProof.EndTurn(player);
        var prey2 = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        var striker = player.BoardZone.First(m => m.Card.Id == Id || m.Card.Id == MechanicProof.Ogre);
        Generic.DamageCharFunc.Invoke((IPlayable)striker, prey2, 1, false);
        game.DeathProcessingAndAuraUpdate();
        Check(prey2.Zone.Type == Zone.GRAVEYARD && player.BoardZone.All(m => m.Card.Id != Wyvern),
            $"an exact kill on the opponent's turn summons nothing: {player.BoardZone.Count} minions");
        MechanicProof.EndTurn(foe);
    }

    // wiki Silence 页的裁定：被授予的随从被沉默，只摘「currently active effects」，光环按次重挂回来。
    private static void SilencingTheGranteeKeepsTheGrant()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        wisp.Silence();
        game.DeathProcessingAndAuraUpdate();
        Check(wisp[GameTag.HONORABLE_KILL] == 1, "silence strips only currently applied effects: the aura re-applies the tag (Silence page)");

        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, wisp, prey)), "the silenced wisp attacks");
        game.DeathProcessingAndAuraUpdate();
        var wyvern = player.BoardZone.FirstOrDefault(m => m.Card.Id == Wyvern);
        Check(prey.Zone.Type == Zone.GRAVEYARD && wyvern != null,
            "the grant still fires from the silenced grantee: the wyvern is summoned");
    }

    // 沉默穆维里克本身断授予（Silence 页：「ongoing effects can be removed by silencing a minion that is
    // generating the effect」）：光环散、标签退、打死不召。
    private static void SilencingTheGrantorStopsIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mulverick = LeagueCardsProof.Summon(player, Id);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        mulverick.Silence();
        game.DeathProcessingAndAuraUpdate();
        Check(mulverick[GameTag.HONORABLE_KILL] != 1 && wisp[GameTag.HONORABLE_KILL] != 1,
            "silencing the grantor dissolves the aura: no friendly minion carries the tag");

        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, wisp, prey)), "the wisp attacks");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD && player.BoardZone.All(m => m.Card.Id != Wyvern),
            $"a silenced grantor grants nothing: {player.BoardZone.Count} minions");
    }

    // 授予者死了断授予。
    private static void DeadGrantorStopsIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mulverick = LeagueCardsProof.Summon(player, Id);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Damage(game, mulverick, 5);
        game.DeathProcessingAndAuraUpdate();
        Check(mulverick.Zone.Type == Zone.GRAVEYARD && wisp[GameTag.HONORABLE_KILL] != 1,
            "a dead grantor leaves no tag on the board");

        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, wisp, prey)), "the wisp attacks");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD && player.BoardZone.All(m => m.Card.Id != Wyvern),
            $"a dead grantor grants nothing: {player.BoardZone.Count} minions");
    }

    // 冒烟：穆维里克在场的完整一局。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, MechanicProof.Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Any(m => m.Card.Id == Id), "Mulverick is on the board");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, wisp, prey)), "the wisp attacks in the smoke line");
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Any(m => m.Card.Id == Wyvern), "the smoke line ends with a Strike Wyvern on the board");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
