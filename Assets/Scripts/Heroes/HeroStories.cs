using HommClone.Creatures;
using HommClone.World;

namespace HommClone.Heroes
{
    /// <summary>
    /// What the heroes of each faction are called and where they come from.
    /// </summary>
    public static class HeroStories
    {
        public static string GetClassName(Faction faction) => faction switch
        {
            Faction.Haven => "Knight",
            Faction.Inferno => "Demon Lord",
            Faction.Necropolis => "Necromancer",
            Faction.Academy => "Wizard",
            Faction.Sylvan => "Ranger",
            Faction.Dungeon => "Warlock",
            Faction.Fortress => "Runemage",
            Faction.Stronghold => "Barbarian",
            _ => "Wanderer"
        };

        public static string GetStory(HeroData hero) => string.Format(GetText(hero.faction), hero.heroName);

        private static string GetText(Faction faction) => faction switch
        {
            Faction.Haven =>
                "{0} took the oath at sixteen, on a cold morning, with a borrowed sword. The captain laughed at the sword and never again at the one who held it.\n" +
                "Since then {0} has kept roads open, bridges standing and promises made. Peasants know the banner from afar and wave; they also know that taxes follow it.\n" +
                "Now the crown calls once more, and the old company has gathered. Nobody asked how long the campaign would last.",
            Faction.Inferno =>
                "In the burning halls rank is taken, not given. {0} took the first one from a rival who boasted too long, and the second one from a master who slept too well.\n" +
                "Those who march with {0} do so out of fear, greed or curiosity. {0} finds all three equally useful.\n" +
                "The gates to the surface stand open again. Up there the grass is still green, and that is an insult.",
            Faction.Necropolis =>
                "{0} was a physician once and lost a whole village to a fever in a single winter. On the last night {0} stopped asking how to heal and began to ask why it had to end at all.\n" +
                "The answer took years, and most of what was warm about the one who sought it. The village walks again. It does not complain, and it never sleeps.\n" +
                "Every battlefield is a harvest, says {0}, and there is no need to hurry. Everyone arrives in the end.",
            Faction.Academy =>
                "The masters expelled {0} twice, once for asking the wrong question and once for answering it. The tower in question has since been rebuilt.\n" +
                "Golems, gremlins and stranger things followed {0} into the desert, where nobody minds the noise. There the work went on, and it went well.\n" +
                "Theory has been exhausted. What remains is an experiment in the open field, with careful notes.",
            Faction.Sylvan =>
                "{0} learned to read from tracks in the snow, long before anyone brought a book into the forest. The trees say little, but they never lie.\n" +
                "When the woodcutters came with soldiers, {0} sent back their axes, neatly bundled, and one arrow on top. They understood for almost ten years.\n" +
                "This time they have brought an army. So the forest has sent one too.",
            Faction.Dungeon =>
                "Under the mountains a kind word is an opening move. {0} grew up as the seventh of seven heirs and is, for reasons nobody discusses, the only one left.\n" +
                "Magic came easily, patience did not. {0} learned it from the dragons, who can wait a century for the right moment and still arrive hungry.\n" +
                "The surface is bright, loud and badly guarded. It will do.",
            Faction.Fortress =>
                "{0} cut the first rune at the age of eight, into the kitchen table. It is still warm to the touch, and the family still eats there.\n" +
                "A runemage is judged by what holds: a gate, a shield, a word. All three of {0}'s have been tested, some of them by dragons.\n" +
                "The mountain halls were robbed while the clan was at prayer. The names of the thieves are carved in stone now. They will be crossed out one by one.",
            Faction.Stronghold =>
                "{0} was born during a raid, in a saddle, and has been in a hurry ever since. The steppe teaches quickly, and it teaches each lesson once.\n" +
                "Magic is for those who fear a straight fight, says {0}, and spits. Then {0} rides out in front, because that is where a leader belongs.\n" +
                "The free clans have chained nobody and will wear no chains. Whoever builds walls on their land should build them high.",
            _ =>
                "Nobody knows where {0} comes from, and {0} has told the story differently each time.\n" +
                "What is certain is this: wherever the road turned dangerous, {0} was already there, paid in advance and in a good mood."
        };
    }
}
