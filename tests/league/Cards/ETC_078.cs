// MC布林顿（ETC_078，引擎文件 Sets/League/ETC_078.cs）的逐卡证明：卡表数值、卡面文本、
// 两把麦克风的行在 facts、行为在它们各自的单卡文件、战吼双方各装备一把 1/2 麦克风（自己黄金、对手破损）、
// 破损麦克风使对手受到的所有伤害 +1（0 点伤害不加）、自己不受这加成、麦克风离手即失效、
// 末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class MCBlingtronProof
{
    private const string Id = "ETC_078";
    private const string BrokenMic = "ETC_078t";
    private const string GoldenMic = "ETC_078t2";

    [GroupProof("card-ETC_078")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        EquipsBothMicrophones();
        BrokenMicAddsDamageTaken();
        TheCurseEndsWithTheWeapon();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.LEGENDARY,
            $"MC Blingtron is a 5 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} {card.Class} legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Both players equip 1/2 Microphones. Your opponent's increases all damage they take by 1!"), $"its text: {text}");
        Check(Cards.FromId(BrokenMic) != null && Cards.FromId(GoldenMic) != null,
            "both microphone weapons have league rows (facts definitions; their behaviour is declared in their own card files)");
    }

    // 战吼：自己拿黄金麦克风（1 攻 2 耐久，无文本），对手拿破损麦克风。
    private static void EquipsBothMicrophones()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var mine = player.Hero.Weapon;
        var theirs = foe.Hero.Weapon;
        Check(mine != null && mine.Card.Id == GoldenMic && mine.AttackDamage == 1 && mine.Durability == 2,
            $"I equip the Golden Microphone 1/2: {mine?.Card.Id} {mine?.AttackDamage}/{mine?.Durability}");
        Check(theirs != null && theirs.Card.Id == BrokenMic && theirs.AttackDamage == 1 && theirs.Durability == 2,
            $"the opponent equips the Broken Microphone 1/2: {theirs?.Card.Id} {theirs?.AttackDamage}/{theirs?.Durability}");
        Check(string.IsNullOrEmpty(mine.Card.Text) && theirs.Card.Text.Contains("additional damage"),
            "the curse text rides the opponent's mic only");
    }

    // 破损麦克风：对手英雄挨 2 点实际掉 3；自己英雄挨 2 还是 2。
    private static void BrokenMicAddsDamageTaken()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, foe.Hero, 2);
        Check(foe.Hero.Damage == 3, $"the cursed hero takes one extra: 2 became {foe.Hero.Damage}");
        MechanicProof.Damage(game, player.Hero, 2);
        Check(player.Hero.Damage == 2, $"the golden mic adds nothing: 2 stayed {player.Hero.Damage}");
        MechanicProof.Damage(game, foe.Hero, 0);
        Check(foe.Hero.Damage == 3, "a 0 damage hit adds nothing");
    }

    // 麦克风砍坏（对手英雄空挥两次，2 耐久耗尽）之后诅咒失效：再挨 2 点就是 2 点。
    private static void TheCurseEndsWithTheWeapon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);                              // 对手的回合
        Check(game.Process(HeroAttackTask.Any(foe, player.Hero)), "the foe swings the mic once");
        game.DeathProcessingAndAuraUpdate();
        Check(foe.Hero.Weapon.Durability == 1, $"the swing cost one durability: {foe.Hero.Weapon.Durability} left");
        MechanicProof.EndTurn(foe);                                 // 我的回合
        MechanicProof.EndTurn(player);                              // 又到对手
        Check(game.Process(HeroAttackTask.Any(foe, player.Hero)), "the foe swings the mic a second time");
        game.DeathProcessingAndAuraUpdate();
        Check(foe.Hero.Weapon == null, "the broken microphone shattered at 0 durability");
        MechanicProof.Damage(game, foe.Hero, 2);
        Check(foe.Hero.Damage == 2, $"without the mic the curse is gone: 2 stayed {foe.Hero.Damage}");
    }

    // 冒烟：他在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("blingtron", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "MC Blingtron was played in the smoke games");
        Console.WriteLine($"  MC Blingtron was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
