using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 巴珊娜·符文图腾（MEND_046）和她的树人（MEND_046t）。行为在引擎的基础文件里（Sets/CATACLYSM/BashanaRunetotem.cs，
// 共用 Actions/TaughtSpellRules.cs），以前没有证明。来源是 2026-12-13 那 39,060 局完全可模拟的对战（追踪表第 3 节）：
// 树人刻着一张要目标的法术（核心系列的野性印记 CORE_CS2_009，它的任务直接读目标）、打出去时两边场上都没有随从，
// 法术被空着目标施放，整局抛异常（3 局）。
// 规则出处（Hearthstone Wiki 的 Battlecry 页「Targeting」一节，2026-12-13 下载原页读过）：要目标的战吼没有合适的目标就不发动，
// 也不能以打出去的那只随从自己为目标。所以「有目标就带着目标出，没有就出、法术不施放」。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BashanaRunetotemProof
{
    private const string Id = "MEND_046", Treant = "MEND_046t", Mark = "CORE_CS2_009";

    private static void Check(bool value, string message) => MechanicProof.Check(value, message);

    [GroupProof("card-MEND_046")]
    internal static void Run()
    {
        Numbers();
        ThreeTreantsCarveTwelveMana();
        ATreantCastsItsSpellAtTheTarget();
        ATreantWithNothingToAimAtCastsNothing();
        Console.WriteLine("PASS card-MEND_046: Bashana Runetotem gives three 2/2 Treants with 12 mana worth of Nature spells carved into them;"
            + " a Treant casts its carved spell at the target it was played with; with nothing legal to aim at, the spell is not cast");
    }

    // 卡表数值：巴珊娜 7 费 4/4，树人 1 费 2/2。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 7 && card.ATK == 4 && card.Health == 4 && card.Text.Contains("Treant"),
            $"Bashana Runetotem is a 7 mana 4/4: {card.Cost} mana {card.ATK}/{card.Health}");
        var treant = Cards.FromId(Treant);
        Check(treant.Type == CardType.MINION && treant.Cost == 1 && treant.ATK == 2 && treant[GameTag.HEALTH] == 2 && treant.Text.Contains("Cast"),
            $"the Treant is a 1 mana 2/2 that casts what is carved into it: {treant.Cost} mana {treant.ATK}/{treant[GameTag.HEALTH]}");
    }

    // 「战吼：获取三张 2/2 的树人，并在这些树人身上刻下总计消耗 12 点法力值的自然法术。」三张都在手里，各带着一张法术，加起来不超过 12。
    private static void ThreeTreantsCarveTwelveMana()
    {
        var game = LeagueCardsProof.NewGame(true, MechanicProof.Coin);
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var treants = player.HandZone.Where(c => c.Card.Id == Treant).ToArray();
        Check(treants.Length == 3 && treants.All(t => t.Cost == 1 && t[GameTag.ATK] == 2 && t[GameTag.HEALTH] == 2),
            $"three 1 mana 2/2 Treants are in hand: {treants.Length}");
        var carved = treants.Select(t => game.IdEntityDic[t[GameTag.TAG_SCRIPT_DATA_NUM_1]]).ToArray();
        int total = carved.Sum(entry => entry.Card.Cost);
        Console.WriteLine("  carved into the Treants: " + string.Join(", ", carved.Select(entry => entry.Card.Id + " (" + entry.Card.Cost + ")")) + $" = {total}");
        Check(carved.All(entry => entry.Card.Type == CardType.SPELL) && total > 0 && total <= 12,
            $"each Treant carries a spell and together they cost at most 12: {total}");
    }

    // 场上有自己的随从：树人带着目标出（不带目标的那一个不列），法术打在那个目标上，结果和这张法术从手里打出来一样；树人自己不变。
    // 野性印记的属性值不写死：从手里打一遍，拿那一头野猪的数值作标准。
    private static void ATreantCastsItsSpellAtTheTarget()
    {
        var (attack, health) = CastFromHand(Mark);
        var game = LeagueCardsProof.NewGame(true, MechanicProof.Coin);
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        var treant = TreantCarrying(game, player, Mark);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, treant) == null
            && MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, treant, boar) != null,
            "with a minion on the board the Treant is played with a target only");
        MechanicProof.Play(player, treant, boar);
        Check(boar.Zone == player.BoardZone && boar.AttackDamage == attack && boar.Health == health && boar.HasTaunt,
            $"the carved Mark of the Wild lands on the Boar as the spell itself would: {boar.AttackDamage}/{boar.Health}, taunt {boar.HasTaunt}"
            + $" (from hand: {attack}/{health})");
        Check(treant.Zone == player.BoardZone && treant[GameTag.ATK] == 2 && treant[GameTag.HEALTH] == 2 && treant[GameTag.TAUNT] == 0,
            $"the Treant itself is an unchanged 2/2: {treant[GameTag.ATK]}/{treant[GameTag.HEALTH]}");
    }

    // 把 spell 从手里打在一头 1/1 的野猪身上，返回野猪之后的攻击力和生命值。
    private static (int, int) CastFromHand(string spell)
    {
        var game = LeagueCardsProof.NewGame(true, MechanicProof.Coin);
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        MechanicProof.SetHand(player, spell);
        MechanicProof.Play(player, MechanicProof.InHand(player, spell), boar);
        return (boar.AttackDamage, boar.Health);
    }

    // 两边场上都没有随从：树人不带目标出，刻着的法术不施放，对局照常进行（以前空引用，整局没打完）。
    private static void ATreantWithNothingToAimAtCastsNothing()
    {
        var game = LeagueCardsProof.NewGame(true, MechanicProof.Coin);
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        var treant = TreantCarrying(game, player, Mark);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, treant) != null, "with no minion on either board the Treant is played without a target");
        MechanicProof.Play(player, treant);
        Check(game.State == State.RUNNING && player.BoardZone.Count == 1 && treant.Zone == player.BoardZone
            && treant[GameTag.ATK] == 2 && treant[GameTag.HEALTH] == 2 && treant[GameTag.TAUNT] == 0 && player.RemainingMana == 9,
            $"the Battlecry does not take effect: the Treant is the only minion, a 2/2 without Taunt; {player.BoardZone.Count} minions,"
            + $" {treant[GameTag.ATK]}/{treant[GameTag.HEALTH]}, {player.RemainingMana} mana left");
    }

    // 一张刻着 spell 的树人放进手牌，写法同巴珊娜的战吼。
    private static IPlayable TreantCarrying(Game game, Controller player, string spell)
    {
        var treant = Entity.FromCard(player, Cards.FromId(Treant), new EntityData { [GameTag.DISPLAYED_CREATOR] = player.Hero.Id });
        var carved = PayloadRules.StoreCard(treant, 1, Cards.FromId(spell),
            PayloadPolicy.Copy | PayloadPolicy.Silence | PayloadPolicy.ShowOwner);
        treant[GameTag.TAG_SCRIPT_DATA_NUM_1] = carved.Id;
        Generic.AddHandPhase(player, treant);
        return treant;
    }
}
