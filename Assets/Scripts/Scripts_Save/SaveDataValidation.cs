using System;
using System.Collections.Generic;
using System.IO;

public static class SaveDataValidation
{
    public const int CurrentVersion = 1;

    public static void Validate(SaveData data)
    {
        if (data == null) Fail("Save data is empty.");
        if (data.version != CurrentVersion)
            throw new NotSupportedException("Unsupported save version: " + data.version);
        DateTimeOffset timestamp;
        if (!DateTimeOffset.TryParse(data.savedAtUtc, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out timestamp)) Fail("Invalid save timestamp.");
        if (!Finite(data.playTimeSeconds) || data.playTimeSeconds < 0f || data.gold < 0 ||
            data.maxSlots < 1 || data.chapter < 0 || !Finite(data.qualityLossMultiplier) ||
            data.qualityLossMultiplier < 0f || data.qualityLossMultiplier > 1f)
            Fail("Invalid player values.");
        if (data.items == null || data.lostItems == null || data.equipped == null ||
            data.activeQuestIds == null || data.completedQuestIds == null ||
            data.flags == null || data.deliveredQualities == null) Fail("Missing save lists.");
        if (data.items.Count > data.maxSlots) Fail("Inventory exceeds bag capacity.");
        bool hasCheckpointScene = !string.IsNullOrWhiteSpace(data.checkpointSceneName);
        bool hasCheckpointId = !string.IsNullOrWhiteSpace(data.checkpointId);
        if (hasCheckpointScene != hasCheckpointId) Fail("Checkpoint scene and ID must both be set or both be empty.");
        // Equipment restore is intentionally deferred; never silently discard it.
        if (data.equipped.Count > 0)
            throw new NotSupportedException("Equipment saving/loading is not implemented yet.");
        ValidateItems(data.items);
        ValidateItems(data.lostItems);
        ValidateScrolls(data);
        ValidateBagUpgrades(data);
        var active = UniqueIds(data.activeQuestIds);
        var completed = UniqueIds(data.completedQuestIds);
        var pinned = data.pinnedQuestIds != null
            ? UniqueIds(data.pinnedQuestIds)
            : new HashSet<string>(StringComparer.Ordinal);
        if (active.Overlaps(completed)) Fail("A quest is both active and completed.");
        if (!active.IsSupersetOf(pinned)) Fail("A pinned quest is not active.");
        var flags = UniqueIds(data.flags);
        if (flags.Contains(QuestManager.FlagTutorialDone) != data.tutorialCompleted)
            Fail("Tutorial completion flag does not match saved state.");
        var records = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in data.deliveredQualities)
        {
            if (record == null || string.IsNullOrWhiteSpace(record.questId) ||
                !completed.Contains(record.questId) || !records.Add(record.questId) || record.qualities == null)
                Fail("Invalid delivered quality record.");
            foreach (int quality in record.qualities)
                if (quality < 0 || quality > Inventory.FullQuality) Fail("Invalid delivered quality.");
        }
    }

    private static void ValidateItems(List<SavedItem> items)
    {
        foreach (var item in items)
            if (item == null || string.IsNullOrWhiteSpace(item.itemId) ||
                item.quality < 0 || item.quality > Inventory.FullQuality) Fail("Invalid inventory item.");
    }

    private static void ValidateBagUpgrades(SaveData data)
    {
        if (data.bagUpgrades == null) return;
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in data.bagUpgrades)
            if (entry == null || entry.slot < 0 || entry.slot >= Math.Min(data.maxSlots, BagUpgradeRules.MaxSlots) ||
                !Enum.IsDefined(typeof(BagSlotEffect), entry.effect) ||
                entry.level < 1 || entry.level > BagUpgradeRules.MaxLevel ||
                !used.Add(entry.slot + "/" + entry.effect)) Fail("Invalid bag upgrade.");
    }

    private static void ValidateScrolls(SaveData data)
    {
        if (data.scrolls != null)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in data.scrolls)
                if (entry == null || string.IsNullOrWhiteSpace(entry.scrollId) || entry.count < 1 || !ids.Add(entry.scrollId))
                    Fail("Invalid magic scroll.");
        }
        if (data.openedChestIds != null) UniqueIds(data.openedChestIds);
        if (data.attachedScrolls != null)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in data.attachedScrolls)
                if (entry == null || string.IsNullOrWhiteSpace(entry.scrollId) ||
                    !Enum.IsDefined(typeof(EquipSlotType), entry.slotType) ||
                    entry.index < 0 || entry.index >= PlayerEquipment.ScrollSlotsPerEquipment ||
                    !used.Add(entry.slotType + "/" + entry.index)) Fail("Invalid attached scroll.");
        }
    }

    private static HashSet<string> UniqueIds(List<string> ids)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in ids)
            if (string.IsNullOrWhiteSpace(id) || !found.Add(id)) Fail("Empty or duplicate ID in save.");
        return found;
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static void Fail(string message) => throw new InvalidDataException(message);
}
