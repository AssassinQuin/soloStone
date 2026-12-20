using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 强力裁决（CAP_404，dbf 127058，引擎文件 Sets/League/CAP_404.cs，在 ESCAPEFROM_VIOLET_HOLD/EscapeFromVioletHoldCards.cs 按 standard-module 登记，卡表没有带指纹的行）
// 和它的附魔破坏气氛（CAP_404e，dbf 127059）：2 费法术，下个回合敌方随从牌 +2 费，两张 3/3 卧底小鬼
// 进敌方牌库。2026-12-18 重演对账（game-2026_12_14_22_03_28-04 第 40 步）：税随施法挂上（施法者的回合内
// 记录里对手手牌已是加税后的费用），对手回合结束撤——旧登记挂在对手回合开始的触发上，窗口对不上，已转
// 标准文件。一组断言：登记一次、卡表数值、两张小鬼进敌方牌库、税当刻生效、对手回合结束撤、冒烟。
internal static class CAP_404Proof
{
    private const string Id = "CAP_404";
    private const string Imp = "CAP_400t2t";
    private const string Victim = "CS2_120";    // 河流鳄鱼：2/3，挂税后 4 费

    [GroupProof("card-CAP_404")]
    internal static void Run()
    {
        // 标准模块登记（池目录把这张卡钉成 standard-module：进 StandardSets 的收集表 + EffectModules 按号有行为）。
        Check(EffectModules.ByDbfId.ContainsKey(127058) && EffectModules.ByDbfId.ContainsKey(127059)
            && StandardSets.CollectibleIds.Contains(Id),
            "CAP_404 and CAP_404e are registered as a standard-module member");
        Numbers();
        ImpsIntoTheEnemyDeck();
        TaxStartsImmediately();
        TaxExpiresAfterTheOpponent();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2,
            $"Harsh Sentence is a 2 mana spell: {card.Cost} mana");
        Check(Cards.FromId("CAP_404e").Type == CardType.ENCHANTMENT,
            "the tax enchantment CAP_404e is registered with the card");
    }

    private static void ImpsIntoTheEnemyDeck()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        int deckBefore = game.Player2.DeckZone.Count;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(game.Player2.DeckZone.Count == deckBefore + 2
            && game.Player2.DeckZone.Count(card => card.Card.Id == Imp) == 2,
            $"two 3/3 Moarglanders enter the enemy deck: {game.Player2.DeckZone.Count} (was {deckBefore})");
    }

    private static void TaxStartsImmediately()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Victim);
        game.DeathProcessingAndAuraUpdate();
        var victim = MechanicProof.InHand(player, Victim);
        Check(victim.Cost == 2, $"the own minion costs 2 before the cast: {victim.Cost} mana");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        // 税挂的是对手的手牌：施法者这边的手牌不受影响；对手手里的随从当刻就 +2（还是施法者的回合）。
        var enemyMinion = game.Player2.HandZone.FirstOrDefault(card => card.Card.Type == CardType.MINION);
        Check(enemyMinion != null && enemyMinion.Cost == enemyMinion.Card.Cost + 2,
            $"the enemy minion in hand is taxed immediately during the caster's turn: {enemyMinion?.Cost} mana");
    }

    private static void TaxExpiresAfterTheOpponent()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        var taxed = enemy.HandZone.FirstOrDefault(card => card.Card.Type == CardType.MINION);
        Check(taxed != null && taxed.Cost == taxed.Card.Cost + 2,
            $"the enemy minion is taxed during its own turn: {taxed?.Cost} mana");
        MechanicProof.EndTurn(enemy);
        Check(taxed.Cost == taxed.Card.Cost,
            $"the tax expires at the end of the enemy's turn: {taxed.Cost} mana");
    }

    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(game.Player2.DeckZone.Count >= 2, "the cast resolves and the game moves on");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
