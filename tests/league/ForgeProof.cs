using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 熔锻（Actions/HandActionRules、Tasks/PlayerTasks/HandActionTask）的规则，一条一个场景；规则出处写在 HandActionRules 的说明里，
// 最后一段是冒烟局。三张熔锻卡的数值在 tests/league/Cards/。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ForgeProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private const string Sanitize = "YOG_502";      // 清理污染：4 费；熔锻后 YOG_502t
    private const string Forged = "YOG_502t";
    private const string Protocol = "TTN_430";      // 造物协议：2 费；熔锻后 TTN_430t
    private const string Traps = "TTN_302";         // 泰坦锻造陷阱：2 费；熔锻后 TTN_302t

    [GroupProof("forge")]
    internal static void Run()
    {
        CostsTwoMana();
        NeedsTwoMana();
        StaysInPlace();
        KeepsEnchantments();
        IsNotPlaying();
        OnlyOnce();
        Smoke();
    }

    private static void Forge(Game game, Controller player, IPlayable card)
    {
        var task = MechanicProof.Find(player, PlayerTaskType.HAND_ACTION, card);
        Check(task is HandActionTask, "a Forge card in hand offers the hand action: " + card.Card.Id);
        Check(game.Process(task), "forging is accepted: " + card.Card.Id);
    }

    // 在手里花 2 费，这张牌换成熔锻版；牌没有被打出。
    private static void CostsTwoMana()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Sanitize);
        var sanitize = MechanicProof.InHand(player, Sanitize);
        MechanicProof.Mana(player, 3);
        Forge(game, player, sanitize);
        var forged = MechanicProof.InHand(player, Forged);
        Check(forged.Id == sanitize.Id && player.RemainingMana == 1 && player.UsedMana == 2,
            $"the card becomes the Forged one in place and 2 mana is spent: mana left {player.RemainingMana}");
        Check(player.BoardZone.Count == 0 && player.GraveyardZone.Count == 0 && player.Hero.Armor == 0,
            "forging does not play the card: nothing of its effect happened");
    }

    private static void NeedsTwoMana()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Sanitize);
        var sanitize = MechanicProof.InHand(player, Sanitize);
        MechanicProof.Mana(player, 1);
        Check(MechanicProof.Finds(player, PlayerTaskType.HAND_ACTION, sanitize).Length == 0, "with 1 mana there is no hand action");
        MechanicProof.Mana(player, 2);
        Check(MechanicProof.Finds(player, PlayerTaskType.HAND_ACTION, sanitize).Length == 1, "with 2 mana there is");
    }

    // 卡留在原来的手牌位置。
    private static void StaysInPlace()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Wisp, Sanitize, MechanicProof.Ogre);
        MechanicProof.Mana(player, 2);
        Forge(game, player, MechanicProof.InHand(player, Sanitize));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Wisp, Forged, MechanicProof.Ogre }),
            "the Forged card sits where the card was: " + string.Join(",", MechanicProof.Hand(player)));
    }

    // 保留手里的附魔。
    private static void KeepsEnchantments()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Sanitize);
        var sanitize = MechanicProof.InHand(player, Sanitize);
        CostRules.AddModifier((Playable)sanitize, EffectOperator.SUB, 1);
        Check(sanitize.Cost == 3, $"set up: discounted to {sanitize.Cost}");
        MechanicProof.Mana(player, 5);
        Forge(game, player, sanitize);
        Check(MechanicProof.InHand(player, Forged).Cost == 3 && player.RemainingMana == 3,
            $"the Forged card keeps the (1) discount: costs {MechanicProof.InHand(player, Forged).Cost}; forging still costs 2: mana left {player.RemainingMana}");
    }

    // 不是打出一张牌：不记打出，「你施放法术之后」不触发（法术迸发就是挂在这上面的），那之后打出法术照常触发。
    private static void IsNotPlaying()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Sanitize, MechanicProof.Coin);
        var listener = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        int casts = 0;
        new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = new CustomTask((g, c, s, t, k) => { casts++; }) }.Activate(listener);
        int plays = player.PlayHistory.Count;
        MechanicProof.Mana(player, 4);
        Forge(game, player, MechanicProof.InHand(player, Sanitize));
        Check(player.PlayHistory.Count == plays && casts == 0, $"forging is not playing a card: plays {player.PlayHistory.Count - plays}, after-cast events {casts}");
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Coin));
        Check(player.PlayHistory.Count == plays + 1 && casts == 1, $"a spell played from hand afterwards is recorded and fires after-cast: plays +{player.PlayHistory.Count - plays}, events {casts}");
    }

    private static void OnlyOnce()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Sanitize);
        MechanicProof.Mana(player, 10);
        Forge(game, player, MechanicProof.InHand(player, Sanitize));
        var forged = MechanicProof.InHand(player, Forged);
        Check(MechanicProof.Finds(player, PlayerTaskType.HAND_ACTION, forged).Length == 0, "the Forged card has no hand action left");
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, forged).Length > 0, "the Forged card is played as a normal card");
    }

    // 冒烟：三张熔锻卡加经典牌，贪心策略打对镜子。局局打完，三张都被打出过（熔锻版也算）；数一下熔锻了几次。
    private static void Smoke()
    {
        int forges = 0;
        var ids = new[] { Sanitize, Protocol, Traps };
        var run = MechanicProof.Smoke("forge", ids.Concat(MechanicProof.Classics.Take(12)).ToArray(), (game, task, smoke) => {
            if (task.PlayerTaskType == PlayerTaskType.HAND_ACTION) forges++;
        });
        foreach (string id in ids)
        {
            int plays = run.Played.GetValueOrDefault(id) + run.Played.GetValueOrDefault(id + "t");
            Check(plays > 0, "the Forge card was played: " + id);
        }
        Console.WriteLine($"  forged in play: {forges}; Forged plays: {string.Join(", ", ids.Select(id => id + "t " + run.Played.GetValueOrDefault(id + "t")))}");
    }
}
