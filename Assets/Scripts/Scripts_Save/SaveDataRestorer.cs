using System;
using System.Collections.Generic;
using System.IO;

public static class SaveDataRestorer
{
    private sealed class ResolvedState
    {
        public List<LostItem> Bag, Lost;
        public List<QuestData> Active, Completed;
        public Dictionary<string, int[]> Qualities;
        public Dictionary<MagicScrollData, int> Scrolls;
        public List<KeyValuePair<SavedAttachedScroll, MagicScrollData>> Attached;
    }

    // Title-screen preflight: reject unavailable IDs before leaving the menu.
    public static void ValidateForLoad(SaveData data, ItemCatalog items = null, QuestCatalog catalog = null)
    {
        Resolve(data, items, catalog);
    }

    // Call only after the destination scene's player and managers exist.
    // Resolve everything before touching live state; no StartQuest/CompleteQuest calls.
    public static void Restore(SaveData data, Inventory inventory, PlayerWallet wallet,
        QuestManager quests, TutorialManager tutorial, ItemCatalog items = null, QuestCatalog catalog = null)
    {
        if (inventory == null) throw new ArgumentNullException(nameof(inventory));
        if (wallet == null) throw new ArgumentNullException(nameof(wallet));
        if (quests == null) throw new ArgumentNullException(nameof(quests));
        if (tutorial == null) throw new ArgumentNullException(nameof(tutorial));
        ResolvedState state = Resolve(data, items, catalog);

        inventory.RestoreSaveState(data.maxSlots, data.qualityLossMultiplier, state.Bag, state.Lost);
        if (data.bagUpgrades != null)
            foreach (var entry in data.bagUpgrades) inventory.RestoreSlotLevel(entry.slot, entry.effect, entry.level);
        wallet.RestoreSaveState(data.gold);
        PlayerScrolls scrolls = inventory.GetComponent<PlayerScrolls>();
        PlayerEquipment equipment = inventory.GetComponent<PlayerEquipment>();
        if (scrolls != null) scrolls.RestoreSaveState(state.Scrolls, data.openedChestIds ?? new List<string>());
        if (equipment != null)
        {
            equipment.ClearScrollsForRestore();
            foreach (var entry in state.Attached) equipment.RestoreScroll(entry.Key.slotType, entry.Key.index, entry.Value);
        }
        quests.RestoreSaveState(state.Active, state.Completed, data.flags, state.Qualities, data.pinnedQuestIds);
        tutorial.RestoreSaveState(data.tutorialCompleted, data.dungeonGuideShown);
        SaveCheckpointState.Restore(data.checkpointSceneName, data.checkpointId);
        SavePlayTime.Begin(data.playTimeSeconds);

        // Publish after all state is restored. These are refresh events, not quest rewards.
        Notify(inventory.NotifySaveRestored);
        Notify(wallet.NotifySaveRestored);
        if (scrolls != null) Notify(scrolls.NotifySaveRestored);
        if (equipment != null) Notify(equipment.NotifySaveRestored);
        Notify(quests.NotifySaveRestored);
    }

    private static ResolvedState Resolve(SaveData data, ItemCatalog items, QuestCatalog catalog)
    {
        SaveDataValidation.Validate(data);
        items = items != null ? items : ItemCatalog.Load();
        catalog = catalog != null ? catalog : QuestCatalog.Load();
        if (items == null || catalog == null) throw new InvalidOperationException("Save catalogs are missing.");
        items.ValidateIds();
        catalog.ValidateIds();

        List<LostItem> bag = ResolveItems(data.items, items);
        List<LostItem> lost = ResolveItems(data.lostItems, items);
        List<QuestData> active = ResolveQuests(data.activeQuestIds, catalog);
        List<QuestData> completed = ResolveQuests(data.completedQuestIds, catalog);
        var qualityRecords = new Dictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var entry in data.deliveredQualities)
        {
            QuestData quest = catalog.FindById(entry.questId);
            if (quest == null || entry.qualities.Length != quest.requiredItems.Count)
                throw new InvalidDataException("Delivered quality record does not match quest: " + entry.questId);
            qualityRecords.Add(entry.questId, entry.qualities);
        }

        var state = new ResolvedState { Bag = bag, Lost = lost, Active = active, Completed = completed, Qualities = qualityRecords };
        ResolveScrolls(data, state);
        return state;
    }

    // Saves made before scrolls existed have empty (or missing) lists here.
    private static void ResolveScrolls(SaveData data, ResolvedState state)
    {
        state.Scrolls = new Dictionary<MagicScrollData, int>();
        state.Attached = new List<KeyValuePair<SavedAttachedScroll, MagicScrollData>>();
        ScrollCatalog catalog = ScrollCatalog.Load();
        if (catalog == null) throw new InvalidOperationException("Resources/ScrollCatalog is missing.");

        if (data.scrolls != null)
            foreach (var entry in data.scrolls) state.Scrolls.Add(RequireScroll(catalog, entry.scrollId), entry.count);
        if (data.attachedScrolls != null)
            foreach (var entry in data.attachedScrolls)
                state.Attached.Add(new KeyValuePair<SavedAttachedScroll, MagicScrollData>(entry, RequireScroll(catalog, entry.scrollId)));
    }

    private static MagicScrollData RequireScroll(ScrollCatalog catalog, string id)
    {
        MagicScrollData scroll = catalog.FindById(id);
        if (scroll == null) throw new InvalidDataException("Unknown scroll ID: " + id);
        return scroll;
    }

    private static void Notify(Action refresh)
    {
        try { refresh(); }
        catch (Exception e) { UnityEngine.Debug.LogException(e); }
    }

    private static List<LostItem> ResolveItems(List<SavedItem> saved, ItemCatalog catalog)
    {
        var result = new List<LostItem>(saved.Count);
        foreach (var entry in saved)
        {
            ItemData item = catalog.FindById(entry.itemId);
            if (item == null) throw new InvalidDataException("Unknown item ID: " + entry.itemId);
            result.Add(new LostItem { item = item, quality = entry.quality });
        }
        return result;
    }

    private static List<QuestData> ResolveQuests(List<string> ids, QuestCatalog catalog)
    {
        var result = new List<QuestData>(ids.Count);
        foreach (string id in ids)
        {
            QuestData quest = catalog.FindById(id);
            if (quest == null) throw new InvalidDataException("Unknown quest ID: " + id);
            result.Add(quest);
        }
        return result;
    }
}
