using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
namespace SabberStoneCore.Actions
{
    /// <summary>Hero tags that belong to the player, not the hero entity: they follow the player's current hero on every
    /// hero swap (a played hero card, or a replacement such as Lord Jaraxxus). Today only Godfrey the Betrayer's portal.</summary>
    internal static class PlayerboundHeroTags
    {
        private static readonly GameTag[] Tags = { (GameTag)4717 };
        // 佩戴者注册面：哪些附魔是「玩家绑定英雄标签」的佩戴者（Godfrey 的 JAIL_509e），附魔在自己的注册处声明；
        // 移除清标签、换抽顶替、终局清扫都问这里，引擎读点不点名附魔 ID。
        private static readonly HashSet<string> Bearers = new HashSet<string>();

        /// <summary>Registers an enchantment as a player-bound hero-tag bearer; called from the enchantment's own registration.</summary>
        internal static void Declare(Card card) => Bearers.Add(card.Id);
        internal static bool IsBearer(Card card) => Bearers.Contains(card.Id);
        /// <summary>The controller's bearer enchantment, or null when absent.</summary>
        internal static Enchantment BearerOf(Controller controller) =>
            controller.AppliedEnchantments?.FirstOrDefault(e => IsBearer(e.Card));

        /// <summary>Clears the tags on the outgoing hero and returns their values, before the swap writes any history.</summary>
        internal static int[] Take(Hero from)
        {
            var values = new int[Tags.Length];
            for (int i = 0; i < Tags.Length; i++)
            {
                values[i] = from[Tags[i]];
                if (values[i] != 0) from[Tags[i]] = 0;
            }
            return values;
        }
        /// <summary>Sets the taken values on the new hero.</summary>
        internal static void Give(Hero to, int[] values)
        {
            for (int i = 0; i < Tags.Length; i++)
                if (values[i] != 0) to[Tags[i]] = values[i];
        }
        /// <summary>Zeroes every player-bound tag on the hero (bearer removal, match end).</summary>
        internal static void Clear(Hero hero)
        {
            foreach (var tag in Tags)
                if (hero[tag] != 0) hero[tag] = 0;
        }
    }
}
