using System.Collections.Generic;
using System.Linq;
using Heartforge.Gameplay.Cards;
using NUnit.Framework;
using UnityEditor;

namespace Heartforge.Editor.Tests
{
    // Playtest 2026-11-22: Rapid Chamber (Common) and Focused Lens (Rare) both read "+25 % weapon
    // damage" - two cards that do exactly the same are a wasted pick. Class cards (one per class)
    // and weapon cards (they grant a weapon) may share effects by design.
    public sealed class CardDistinctnessTests
    {
        [Test]
        public void NoTwoCardsHaveTheSameEffects()
        {
            var seen = new Dictionary<string, string>();
            var duplicates = new List<string>();

            foreach (var guid in AssetDatabase.FindAssets("t:CardData"))
            {
                var card = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));

                if (card == null || card.IsClassCard || card.IsWeaponCard || card.Effects == null || card.Effects.Length == 0)
                {
                    continue;
                }

                var key = string.Join(";", card.Effects.Where(effect => effect != null)
                    .Select(effect => effect.Target + ":" + effect.Operation + ":" + effect.Value.ToString("0.###"))
                    .OrderBy(part => part));

                if (seen.TryGetValue(key, out var other))
                {
                    duplicates.Add(other + " = " + card.name + " (" + key + ")");
                }
                else
                {
                    seen[key] = card.name;
                }
            }

            Assert.IsEmpty(duplicates, string.Join("\n", duplicates));
        }
    }
}
