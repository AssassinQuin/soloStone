// 哈卡的鲜血（TRL_541t，dbf 50455）：哈卡亡语洗进双方牌库的「抽到即施放」法术，卡文两句「造成 3 点伤害，
// 之后将两张该牌的复制洗入你的牌库」。基线文件的定义多出一句卡文外的 DrawTask（抽到即施放本身已另抽一张，
// 这一句让每次抽到即施放多抽一张、连成抽血级联）；本文件整体替换成卡文的两句（proof：tests/league/Cards/TRL_541t.cs）。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class HakkarsBlood
    {
        internal const int DbfId = 50455;

        [LeagueCard("TRL_541t", DbfId, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                TopdeckTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.HERO),
                    new CopyTask(EntityType.SOURCE, Zone.DECK, 2))
            };
        }
    }
}
