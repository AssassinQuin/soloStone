using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 发现配方声明面（Actions/DiscoverRecipeRules.cs + facts/league/catalogs/discover-recipes.json）：
// 卡按语义 kind 声明发现配方，过滤 spec 从目录读，引擎源码零卡牌 id。
// 闸 Declare→RecipeOf 读回、各 kind 的过滤格逐项、未声明返回 null 不抛、错用当场抛（未知 kind、
// costParam kind 缺 cost、固定 kind 给 cost）。转录一致性（目录键 == KnownKinds、kind 数、关键格）
// 在 CatalogsProof 的 discover-recipes 节。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DiscoverRecipesProof
{
    [GroupProof("discover-recipes")]
    internal static void Run()
    {
        ReadBack();
        Dimensions();
        Undeclared();
        Misuse();
        Console.WriteLine("PASS discover-recipes: declared kinds read back as their catalog filters");
    }

    // 声明后读回：口径是发现工厂的 ControllerAndNeutral + discoverFallback。
    private static void ReadBack()
    {
        var card = Cards.FromId("CS2_120"); // dummy 只做场景（AGENTS.md）
        Check(DiscoverRecipeRules.RecipeOf(card) == null, "an undeclared card has no recipe");
        DiscoverRecipeRules.Declare(card, "secrets");
        var recipe = DiscoverRecipeRules.RecipeOf(card);
        Check(recipe != null && recipe.Value.Type == CardType.SPELL && recipe.Value.Keyword == GameTag.SECRET,
            "secrets reads back as SPELL + SECRET");
        Check(recipe.Value.ClassMode == PoolClassMode.ControllerAndNeutral && recipe.Value.DiscoverFallback,
            "a plain recipe is the ControllerAndNeutral discover scope");
    }

    // 目录的过滤维度逐项断言（类型 / 种族 / 关键字 / 职业口径 / 费用参数槽）。
    private static void Dimensions()
    {
        (string Id, string Kind)[] plain =
        {
            ("CS2_029", "spells"), ("CS2_231", "beasts"), ("GAME_005", "dragons"), ("CS2_172", "demons"),
            ("NEW1_030", "mechs"), ("EX1_002", "weapons"), ("CS2_042", "other-class-spells"),
            ("CS2_046", "any-class-weapons"), ("NEW1_026", "deathrattle-minions")
        };
        foreach (var (id, kind) in plain)
            DiscoverRecipeRules.Declare(Cards.FromId(id), kind);
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("CS2_029")).Value.Type == CardType.SPELL
              && DiscoverRecipeRules.RecipeOf(Cards.FromId("CS2_029")).Value.Keyword == null,
            "spells filters by SPELL type only");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("CS2_231")).Value.Race == Race.BEAST, "beasts is BEAST minions");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("GAME_005")).Value.Race == Race.DRAGON, "dragons is DRAGON minions");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("CS2_172")).Value.Race == Race.DEMON, "demons is DEMON minions");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("NEW1_030")).Value.Race == Race.MECHANICAL, "mechs is MECHANICAL minions");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("EX1_002")).Value.Type == CardType.WEAPON
              && DiscoverRecipeRules.RecipeOf(Cards.FromId("EX1_002")).Value.Race == null,
            "weapons filters by WEAPON type");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("CS2_042")).Value.ClassMode == PoolClassMode.OtherClass,
            "other-class-spells reads from another class");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("CS2_046")).Value.ClassMode == PoolClassMode.Any,
            "any-class-weapons reads from any class");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("NEW1_026")).Value.Keyword == GameTag.DEATHRATTLE,
            "deathrattle-minions filters by the DEATHRATTLE keyword");

        // 费用参数槽：exact 填两界，max 只填上限（下限留空）。
        var exact = Cards.FromId("CS2_053");
        DiscoverRecipeRules.Declare(exact, "exact-cost-minions", 8);
        var exactRecipe = DiscoverRecipeRules.RecipeOf(exact);
        Check(exactRecipe.Value.MinCost == 8 && exactRecipe.Value.MaxCost == 8,
            "exact-cost-minions pins both cost bounds to the declared cost");
        var capped = Cards.FromId("CS2_056");
        DiscoverRecipeRules.Declare(capped, "cost-capped-spells", 3);
        var cappedRecipe = DiscoverRecipeRules.RecipeOf(capped);
        Check(cappedRecipe.Value.MaxCost == 3 && cappedRecipe.Value.MinCost == null,
            "cost-capped-spells pins only the upper cost bound");
    }

    // 没声明的读点缺省不抛。
    private static void Undeclared()
    {
        Check(DiscoverRecipeRules.RecipeOf(null) == null, "RecipeOf(null) is null");
        Check(DiscoverRecipeRules.RecipeOf(Cards.FromId("CS2_023")) == null, "a card that never declared reads back null");
    }

    // 错用当场抛：未知 kind、costParam kind 缺 cost、固定 kind 给 cost。
    private static void Misuse()
    {
        Check(Throws(() => DiscoverRecipeRules.Declare(Cards.FromId("CS2_060"), "no-such-kind")),
            "an unknown kind is rejected");
        Check(Throws(() => DiscoverRecipeRules.Declare(Cards.FromId("CS2_060"), "exact-cost-minions")),
            "a costParam kind without a cost is rejected");
        Check(Throws(() => DiscoverRecipeRules.Declare(Cards.FromId("CS2_060"), "spells", 3)),
            "a fixed kind with a cost is rejected");
    }

    private static bool Throws(Action call)
    {
        try
        {
            call();
            return false;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
