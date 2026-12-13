using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 泰坦锻造陷阱（TTN_302，引擎文件 Sets/League/TTN_302.cs）：2 费猎人法术；熔锻版 TTN_302t。
// 「发现并施放一个秘密。熔锻：改为两次。」熔锻本身的规则在 ForgeProof。
internal static class TTN_302Proof
{
    private const string Id = "TTN_302";
    private const string Forged = "TTN_302t";

    [GroupProof("card-TTN_302")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Forged);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 2 && card.Type == CardType.SPELL && card.Class == CardClass.HUNTER && card.ForgeTarget == Forged,
            $"2 mana Hunter spell that forges into TTN_302t: {card.Cost} mana, {card.Type}, {card.Class}, forge {card.ForgeTarget}");
        Check(Cards.FromId(Forged).Cost == 2 && Cards.FromId(Forged).ForgeTarget == null, "the Forged version is a 2 mana spell with no further Forge");
        CastSecrets(Id, 1);
        CastSecrets(Forged, 2);
    }

    // 一号玩家是猎人：选项都是没挂着的猎人秘密，选中哪张哪张进秘密栏；熔锻版连着两次。
    private static void CastSecrets(string played, int times)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var pool = OfflineCardPools.Candidates(game, player.HeroClass, TitanforgedTraps.SecretPool, Cards.FromId(played).AssetId, PoolDestination.Other);
        Console.WriteLine("  Titanforged Traps pool: " + string.Join(", ", pool.Select(c => c.Id)));
        Check(pool.Count >= times && pool.All(c => c.Class == CardClass.HUNTER && c[GameTag.SECRET] == 1),
            $"the pool holds Hunter secrets with behaviour: {pool.Count}");
        MechanicProof.SetHand(player, played);
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, played));
        // 卡面说「发现」：每一段的选完都发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(player);
        for (int i = 0; i < times; i++)
        {
            var offered = MechanicProof.AnswerRaisesDiscoverEvent(game, player, listener, c => c.Card.Class == CardClass.HUNTER);
            Check(player.SecretZone.Any(s => s.Id == offered.Id), $"round {i + 1}: the chosen Secret is cast: {offered.Card.Id}");
        }
        listener.Remove();
        Check(player.SecretZone.Count == times && MechanicProof.PendingOptions(game, player) == 0,
            $"{played}: {times} Secret{(times == 1 ? "" : "s")} in the secret zone and no choice left open: {player.SecretZone.Count}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
