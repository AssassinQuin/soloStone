using SabberStoneCore.Model;

// 武器的销毁队列（引擎级：Model/Entities/Weapon.cs 的 ToBeDestroyed）：写 true 才把英雄进 Game.ClearWeapons，
// 死亡结算里清掉；写 false 不进队列——2026-12-18 重演对账抓到的引擎故障：重演器按记录复原武器时写了
// false（ResyncWeapon），旧写法无条件入队，下一次死亡结算把好武器也清掉了（game-2026_12_14_19_14_53-17，
// 感知宝珠 SCH_259 每次状态复原后都消失）。
// 一组断言：装上、写 false 过一次死亡结算武器还在；写 true 过死亡结算武器清掉；冒烟。
internal static class WeaponDestructionProof
{
    private const string Sphere = "SCH_259";    // 感知宝珠：1 费 0/4 武器

    [GroupProof("weapon-destruction")]
    internal static void Run()
    {
        FalseIsNotADeathNotice();
        TrueStillDestroys();
    }

    private static void FalseIsNotADeathNotice()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Sphere);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Sphere));
        Check(player.Hero.Weapon?.Card.Id == Sphere, "the Sphere of Sapience is equipped");
        player.Hero.Weapon.ToBeDestroyed = false;
        game.DeathProcessingAndAuraUpdate();
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Weapon?.Card.Id == Sphere,
            "setting ToBeDestroyed to false does not queue the weapon for destruction");
    }

    private static void TrueStillDestroys()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Sphere);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Sphere));
        player.Hero.Weapon.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Weapon == null, "setting ToBeDestroyed to true destroys the weapon in the death pass");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
