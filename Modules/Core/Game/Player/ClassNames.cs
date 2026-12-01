// 玩家在游戏里看到的职业名（升级播报这类聊天文本）用中文。基础 7 职业 + 19 个升华都收在这里；
// 没收录的名字（比如模组新加的升华）回退成英文名，不会丢。
public static partial class Game
{
    static readonly Dictionary<string, string> ClassNamesZh = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Marauder"] = "野蛮人",
        ["Ranger"] = "游侠",
        ["Witch"] = "女巫",
        ["Duelist"] = "决斗者",
        ["Templar"] = "圣堂武僧",
        ["Shadow"] = "暗影",
        ["Scion"] = "贵族",

        ["Slayer"] = "处刑者",
        ["Gladiator"] = "卫士",
        ["Champion"] = "冠军",
        ["Deadeye"] = "锐眼",
        ["Warden"] = "守望者",
        ["Raider"] = "掠夺者",
        ["Pathfinder"] = "追猎者",
        ["Juggernaut"] = "勇士",
        ["Berserker"] = "暴徒",
        ["Chieftain"] = "酋长",
        ["Assassin"] = "刺客",
        ["Saboteur"] = "破坏者",
        ["Trickster"] = "欺诈师",
        ["Necromancer"] = "死灵师",
        ["Elementalist"] = "元素使",
        ["Occultist"] = "秘术家",
        ["Inquisitor"] = "判官",
        ["Hierophant"] = "圣宗",
        ["Guardian"] = "守护者",
        ["Ascendant"] = "升华使徒",
    };

    /// <summary>The Chinese name of a class or ascendancy, for text a player reads; anything unknown stays as given.</summary>
    public static string ClassNameZh(string className) =>
        ClassNamesZh.TryGetValue(className, out var zh) ? zh : className;
}
