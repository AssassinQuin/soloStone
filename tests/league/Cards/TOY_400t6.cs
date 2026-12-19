using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

// 恶魔变形（TOY_400t6，引擎文件 Sets/League/TOY_400t6.cs）：5 费法术，
// 「Swap your Hero Power to "Deal 5 damage." After 2 uses, swap it back.」。
// 一张牌一组断言：卡表数值（5 费，希希集上线时的换技能版）、施放后技能换成 0 费之外的邪能冲击
// （TOY_400t6p，1 费「Deal 5 damage」）、用一下打 5 点并换到「Last use」印刷、第二次用完换回
// 原来的技能、再施放不叠（重置成两张用的全新邪能冲击、记忆不覆盖）、注册表里没有邪能冲击的行
// （构造定义，见引擎文件类注释）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_400t6Proof
{
    private const string Id = "TOY_400t6";
    private const string Blast = "TOY_400t6p";        // 两张用：构造的定义
    private const string BlastLast = "TOY_400t6p2";   // 最后一用：构造的定义

    [GroupProof("card-TOY_400t6")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SwapsAndSwingsBackAfterTwoUses();
        RecastResetsToAFreshBlastWithoutStacking();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 5 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.LEGENDARY && !card.Collectible,
            $"Metamorphosis (Ci'Cigi printing) is a 5 mana Demon Hunter legendary spell: {card.Cost} mana, rarity {card.Rarity}");
        // 邪能冲击两张进了 tokens.txt（2026-12-19）转正规登记：有行、有行为、各登记一次。
        MechanicProof.Registered(Blast, BlastLast);
    }

    private static void UsePower(Controller player, ICharacter target)
    {
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        if (task == null)
            System.Console.WriteLine($"  meta-debug: hero power {player.Hero.HeroPower.Card.Id}"
                + $" cost={player.Hero.HeroPower.Cost} exhausted={player.Hero.HeroPower.IsExhausted}"
                + $" uses={player.Hero.HeroPower[(SabberStoneCore.Enums.GameTag)32709]} options="
                + string.Join(",", player.Options().Where(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER)
                    .Select(t => t.Source?.Card.Id + "->" + (t.Target?.Id.ToString() ?? "-"))));
        Check(task != null, "hero power use missing");
        Check(player.Game.Process(task), "hero power use rejected");
    }

    // 施放换技能（5 点伤害），用一下 -5 并换「Last use」，再过一回合用第二下 -5 后换回原技能。
    private static void SwapsAndSwingsBackAfterTwoUses()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        string originalPower = player.Hero.HeroPower.Card.Id;
        Check(foe.Hero.Health == 30, "the enemy hero starts at full");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.HeroPower.Card.Id == Blast, $"the power swapped to Demonic Blast: {player.Hero.HeroPower.Card.Id}");
        Check(player.RemainingMana == 5, $"5 Mana was paid: {player.RemainingMana} left");
        UsePower(player, foe.Hero);
        Check(foe.Hero.Health == 25, $"the blast dealt 5: {foe.Hero.Health} health");
        Check(player.Hero.HeroPower.Card.Id == BlastLast, $"one use left swaps to the Last-use printing: {player.Hero.HeroPower.Card.Id}");
        Check(player.Hero.HeroPower.IsExhausted, "the power is spent for this turn after one use");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        UsePower(player, foe.Hero);
        Check(foe.Hero.Health == 20, $"the second blast dealt 5: {foe.Hero.Health} health");
        Check(player.Hero.HeroPower.Card.Id == originalPower,
            $"after 2 uses the original power is back: {player.Hero.HeroPower.Card.Id}");
    }

    // 再施放不叠：换回两张用的全新邪能冲击，记忆不覆盖——两次用完还是回到同一个原技能。
    private static void RecastResetsToAFreshBlastWithoutStacking()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        string originalPower = player.Hero.HeroPower.Card.Id;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        UsePower(player, foe.Hero);
        Check(player.Hero.HeroPower.Card.Id == BlastLast, "one use is spent");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.HeroPower.Card.Id == Blast,
            $"the recast set a fresh two-use blast instead of stacking: {player.Hero.HeroPower.Card.Id}");
        UsePower(player, foe.Hero);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        UsePower(player, foe.Hero);
        Check(foe.Hero.Health == 15, $"the three blasts dealt 15 in total: {foe.Hero.Health} health");
        Check(player.Hero.HeroPower.Card.Id == originalPower,
            $"the memory survived the recast and the original power returned: {player.Hero.HeroPower.Card.Id}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("metamorphosis-cicigi", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Metamorphosis was played in the smoke games");
        Console.WriteLine("  Metamorphosis was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
