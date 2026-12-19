using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 灰舌将领（BT_423，引擎文件 Sets/League/BT_423.cs）：4 费 3/5 的恶魔猎人普通随从（德莱尼），
// 「嘲讽，吸血」——白板，只有定义标签。
// 一张牌一组断言：卡表数值（4 费 3/5、恶魔猎人普通、德莱尼、嘲讽和吸血在定义标签里）、召唤上场后
// 嘲讽和吸血还在、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AshtongueBattlelordProof
{
    private const string Id = "BT_423";

    [GroupProof("card-BT_423")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SummonedWithKeywords();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 4
            && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.COMMON
            && card.IsRace(Race.DRAENEI),
            $"Ashtongue Battlelord is a 4 mana 3/5 Demon Hunter common Draenei: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, class {card.Class}");
        Check(card[GameTag.TAUNT] == 1 && card[GameTag.LIFESTEAL] == 1,
            $"Taunt {card[GameTag.TAUNT]} and Lifesteal {card[GameTag.LIFESTEAL]} are in the definition tags");
    }

    // 召唤上场：嘲讽和吸血都在（白板随从靠标签工作）。
    private static void SummonedWithKeywords()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var battlelord = LeagueCardsProof.Summon(player, Id);
        Check(battlelord.AttackDamage == 3 && battlelord.Health == 5, $"in play 3/5: {battlelord.AttackDamage}/{battlelord.Health}");
        Check(battlelord.HasTaunt, "the Battlelord has Taunt in play");
        Check(battlelord.HasLifeSteal, "the Battlelord has Lifesteal in play");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ashtongue-battlelord", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ashtongue Battlelord was played in the smoke games");
        Console.WriteLine("  Ashtongue Battlelord was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
