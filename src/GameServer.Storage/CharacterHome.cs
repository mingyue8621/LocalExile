namespace GameServer.Storage;

/// <summary>Shared, uncached read of the Gateway's character home for Auth's next login assignment.</summary>
public static class CharacterHome
{
    // Quests.EndGameAvailable: set when Kitava dies in The Feeding Trough (Act 10), the flag the Gateway adds to the save
    // and never takes back out. Spelled here because GameServer.Storage does not reference the Gateway's quest table.
    const string EndGameAvailable = "EndGameAvailable";

    public static string? SelectedHideout(SaveDatabase database, string character) =>
        database.CharacterText(character, "selected_hideout", "SelectedHideout");

    /// <summary>Whether the character has finished the campaign (Act 10 Kitava). Only such a character is logged in at an
    /// account hideout or a town; one still in the campaign is put back where it logged out.</summary>
    public static bool FinishedCampaign(SaveDatabase database, string character) =>
        database.CharacterQuestFlags(character) is { } flags && flags.Contains(EndGameAvailable, StringComparer.Ordinal);
}
