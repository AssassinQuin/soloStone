// 单卡的行为入口。重印与原版可以在同一个 Configure 方法上分别声明身份。
using System;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>将一个卡牌 ID 绑定到静态 Configure(Card) 方法。</summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class LeagueCardAttribute : Attribute
    {
        internal string Id { get; }
        internal int DbfId { get; }

        /// <summary>记录行为复核时的定义指纹，无指纹的基础行省略此值。</summary>
        public string Version { get; set; }

        /// <summary>指定在标准模块阶段登记，赛制归属仍按系列轮换决定。</summary>
        public bool StandardModule { get; set; }

        /// <summary>声明装载器在此行为之前已应用同 ID 的上游 CardDef。</summary>
        public bool UsesLegacy { get; set; }

        internal LeagueCardAttribute(string id, int dbfId)
        {
            Id = id;
            DbfId = dbfId;
        }
    }
}
