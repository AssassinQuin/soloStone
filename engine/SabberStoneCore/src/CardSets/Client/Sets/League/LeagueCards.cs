using System;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 狂野联赛卡的行为登记表，经 <see cref="EffectModules.ApplyLeague"/> 进来（Loader.CardContainer 在
    /// LeagueFacts.Bind 之后调用）。联赛自己的新卡和代币没有校正定义，走 <c>register</c>；
    /// 校正卡走 <c>registerId</c>：拿的是校正版，配上去的新 Power 动不到注册表那张，普通对局仍是自带行为。
    /// </summary>
    internal static class LeagueCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register, Action<string, Action<Card>> registerId)
        {
            // 校正卡：行为只配在联赛对局用的校正版上。
            registerId("LOOT_017", DarkPact.Configure);
            registerId("LOOT_417", Cataclysm.Configure);

            // 联赛自己的卡和衍生。
            register(RitualOfDoom.DbfId, "Story_09_RitualofDoom", RitualOfDoom.Configure);
            register(RitualOfDoom.DemonDbfId, RitualOfDoom.DemonId, card => card.Implemented = true);   // 5/5 恶魔，没有行为
            register(HandOfGuldan.DbfId, "BT_300", HandOfGuldan.Configure);
            register(WingWelding.DbfId, "TTN_463", WingWelding.Configure);
            register(FurnaceFuel.DbfId, "WW_441", FurnaceFuel.Configure);
            register(SirFinleySeaGuide.DbfId, "TSC_908", SirFinleySeaGuide.Configure);
            register(DominoEffect.DbfId, "MIS_027", DominoEffect.Configure);
            register(ElwynnBoar.DbfId, "SW_075", ElwynnBoar.Configure);
            register(SwordOfAThousandTruths.DbfId, "SW_075t", SwordOfAThousandTruths.Configure);
            register(Fracking.DbfId, "WW_092", Fracking.Configure);
            register(ChamberOfViscidus.DbfId, "WON_103", ChamberOfViscidus.Configure);
        }
    }
}
