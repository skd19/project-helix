using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using ProjectHelix.Components;
using ProjectHelix.Crafting;
using ProjectHelix.Customization;
using ProjectHelix.Inventory;
using ProjectHelix.Weapons;

namespace ProjectHelix.Core;

public sealed class SavedItemEntry
{
    public string ResourcePath { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
}

public sealed class SaveData
{
    public float Health { get; set; } = 100f;
    public List<string> WeaponPaths { get; set; } = new();
    public int ActiveWeaponIndex { get; set; } = 0;
    public Dictionary<string, int> Magazines { get; set; } = new();
    public Dictionary<string, List<string>> WeaponAttachments { get; set; } = new();
    public List<string> UnlockedAttachmentPaths { get; set; } = new()
    {
        "res://data/attachments/optic_red_dot.tres",
        "res://data/attachments/barrel_long.tres",
        "res://data/attachments/grip_vertical.tres",
        "res://data/attachments/stock_tactical.tres",
        "res://data/attachments/mag_extended.tres",
        "res://data/attachments/laser_green.tres"
    };
    public PlayerAppearance Appearance { get; set; } = new();
    public List<SavedItemEntry> Backpack { get; set; } = new();
    public List<SavedItemEntry> Stash { get; set; } = new();
    public float MasterVolume { get; set; } = 0.8f;
    public float JoystickScale { get; set; } = 1.0f;
    public float JoystickOpacity { get; set; } = 0.85f;
    public bool HapticsEnabled { get; set; } = true;
}

/// <summary>
/// Autoload singleton persisting player state, Safe Zone stash, and settings to user://save.json.
/// Also handles multi-channel SFX pooling, haptics, and zone/instance transitions.
/// </summary>
public partial class GameManager : Node
{
    [Signal]
    public delegate void SettingsChangedEventHandler();

    [Signal]
    public delegate void StashChangedEventHandler();

    private const string SavePath = "user://save.json";
    private const int SfxPoolSize = 6;

    public static GameManager? Instance { get; private set; }

    [Signal]
    public delegate void ExtractionCompletedEventHandler(int kills, int lootCount, float elapsedSeconds, string targetScene);

    public SaveData Data { get; private set; } = new();
    public bool HasSavedState { get; private set; }

    public int RaidKills { get; private set; }
    public int RaidLootCount { get; private set; }
    public float RaidElapsedSeconds { get; private set; }
    public bool TrackingRaidTime { get; private set; }

    private readonly List<AudioStreamPlayer> _sfxPool = new();
    private int _sfxNextIndex;
    private readonly Dictionary<string, AudioStream> _sfxCache = new();

    public override void _EnterTree()
    {
        Instance = this;
        LoadFromDisk();
    }

    public override void _Ready()
    {
        for (int i = 0; i < SfxPoolSize; i++)
        {
            AudioStreamPlayer player = new() { Name = $"SfxPlayer_{i}" };
            AddChild(player);
            _sfxPool.Add(player);
        }
        ApplyAudioVolume();
    }

    public override void _Process(double delta)
    {
        if (TrackingRaidTime && !GetTree().Paused)
        {
            RaidElapsedSeconds += (float)delta;
        }
    }

    public void StartRaidTracking()
    {
        RaidKills = 0;
        RaidLootCount = 0;
        RaidElapsedSeconds = 0f;
        TrackingRaidTime = true;
    }

    public void StopRaidTracking()
    {
        TrackingRaidTime = false;
    }

    public void RecordKill()
    {
        RaidKills += 1;
    }

    public void RecordLoot(int amount)
    {
        RaidLootCount += Mathf.Max(0, amount);
    }

    public void CompleteExtraction(Node player, string targetScene)
    {
        TrackingRaidTime = false;
        SavePlayerState(player);
        PlayHaptic(60);
        EmitSignal(SignalName.ExtractionCompleted, RaidKills, RaidLootCount, RaidElapsedSeconds, targetScene);
    }

    public void PlayHaptic(int durationMs = 20)
    {
        if (Data.HapticsEnabled && OS.HasFeature("mobile"))
        {
            Input.VibrateHandheld(durationMs);
        }
    }

    public void PlaySfx(string name, float pitchVariance = 0.06f)
    {
        if (Data.MasterVolume <= 0.01f || _sfxPool.Count == 0)
        {
            return;
        }

        string path = $"res://assets/audio/{name}.wav";
        if (!_sfxCache.TryGetValue(path, out AudioStream? stream))
        {
            if (!ResourceLoader.Exists(path))
            {
                return;
            }
            stream = ResourceLoader.Load<AudioStream>(path);
            if (stream is null)
            {
                return;
            }
            _sfxCache[path] = stream;
        }

        // Prefer an idle player; otherwise cycle round-robin so overlapping shots sound punchy
        AudioStreamPlayer? chosen = null;
        for (int i = 0; i < _sfxPool.Count; i++)
        {
            if (!_sfxPool[i].Playing)
            {
                chosen = _sfxPool[i];
                break;
            }
        }
        chosen ??= _sfxPool[_sfxNextIndex++ % _sfxPool.Count];

        chosen.Stream = stream;
        chosen.PitchScale = 1f + (float)GD.RandRange(-pitchVariance, pitchVariance);
        chosen.Play();
    }

    public void ApplySettings(float volume, float joystickScale, float joystickOpacity)
    {
        Data.MasterVolume = Mathf.Clamp(volume, 0f, 1f);
        Data.JoystickScale = Mathf.Clamp(joystickScale, 0.7f, 1.4f);
        Data.JoystickOpacity = Mathf.Clamp(joystickOpacity, 0.3f, 1.0f);
        ApplyAudioVolume();
        SaveToDisk();
        EmitSignal(SignalName.SettingsChanged);
    }

    private void ApplyAudioVolume()
    {
        int busIdx = AudioServer.GetBusIndex("Master");
        if (busIdx >= 0)
        {
            float db = Data.MasterVolume <= 0.01f ? -80f : Mathf.LinearToDb(Data.MasterVolume);
            AudioServer.SetBusVolumeDb(busIdx, db);
        }
    }

    public void SavePlayerState(Node player)
    {
        if (player.GetNodeOrNull<HealthComponent>("HealthComponent") is { } health)
        {
            Data.Health = health.CurrentHealth;
        }

        if (player.GetNodeOrNull<WeaponComponent>("WeaponComponent") is { } weapon)
        {
            Data.WeaponPaths = weapon.EquippedWeapons
                .Select(w => w.ResourcePath)
                .Where(p => !string.IsNullOrEmpty(p))
                .ToList();
            Data.ActiveWeaponIndex = weapon.ActiveSlotIndex;
            Data.Magazines = weapon.ExportMagazines();
            Data.WeaponAttachments = weapon.ExportAttachments();
        }

        Data.Backpack.Clear();
        if (player.GetNodeOrNull<InventoryComponent>("InventoryComponent") is { } inventory)
        {
            foreach (InventorySlot slot in inventory.Slots)
            {
                if (!string.IsNullOrEmpty(slot.Item.ResourcePath))
                {
                    Data.Backpack.Add(new SavedItemEntry
                    {
                        ResourcePath = slot.Item.ResourcePath,
                        Quantity = slot.Quantity
                    });
                }
            }
        }

        HasSavedState = true;
        SaveToDisk();
    }

    public void RestorePlayerState(Node player)
    {
        if (!HasSavedState)
        {
            return;
        }

        if (player.GetNodeOrNull<InventoryComponent>("InventoryComponent") is { } inventory)
        {
            inventory.Clear();
            foreach (SavedItemEntry entry in Data.Backpack)
            {
                if (ResourceLoader.Exists(entry.ResourcePath) && ResourceLoader.Load<ItemData>(entry.ResourcePath) is { } item)
                {
                    inventory.AddItem(item, entry.Quantity);
                }
            }
        }

        if (player.GetNodeOrNull<HealthComponent>("HealthComponent") is { } health)
        {
            health.RestoreHealth(Data.Health);
        }

        if (player.GetNodeOrNull<WeaponComponent>("WeaponComponent") is { } weapon)
        {
            weapon.ImportState(Data.WeaponPaths, Data.ActiveWeaponIndex, Data.Magazines, Data.WeaponAttachments);
        }
    }

    public bool IsAttachmentUnlocked(string attachmentPath)
        => Data.UnlockedAttachmentPaths.Contains(attachmentPath);

    public void UnlockAttachment(string attachmentPath)
    {
        if (!string.IsNullOrEmpty(attachmentPath) && !Data.UnlockedAttachmentPaths.Contains(attachmentPath))
        {
            Data.UnlockedAttachmentPaths.Add(attachmentPath);
            SaveToDisk();
        }
    }

    public bool CanCraftBlueprint(BlueprintData bp, InventoryComponent inventory)
    {
        if (bp is null)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(bp.OutputAttachmentPath) && IsAttachmentUnlocked(bp.OutputAttachmentPath))
        {
            return false;
        }

        for (int i = 0; i < bp.RequiredItemIds.Length; i++)
        {
            int needed = i < bp.RequiredQuantities.Length ? bp.RequiredQuantities[i] : 1;
            if (inventory.GetItemCount(bp.RequiredItemIds[i]) < needed)
            {
                return false;
            }
        }

        return true;
    }

    public bool CraftBlueprint(BlueprintData bp, Node player)
    {
        InventoryComponent? inv = player.GetNodeOrNull<InventoryComponent>("InventoryComponent");
        if (inv is null || !CanCraftBlueprint(bp, inv))
        {
            return false;
        }

        for (int i = 0; i < bp.RequiredItemIds.Length; i++)
        {
            int needed = i < bp.RequiredQuantities.Length ? bp.RequiredQuantities[i] : 1;
            inv.RemoveItem(bp.RequiredItemIds[i], needed);
        }

        if (!string.IsNullOrEmpty(bp.OutputAttachmentPath))
        {
            UnlockAttachment(bp.OutputAttachmentPath);
            if (player.GetNodeOrNull<WeaponComponent>("WeaponComponent") is { } wpn
                && ResourceLoader.Exists(bp.OutputAttachmentPath)
                && ResourceLoader.Load<WeaponAttachmentData>(bp.OutputAttachmentPath) is { } att)
            {
                wpn.EquipAttachment(att);
            }
        }
        else if (!string.IsNullOrEmpty(bp.OutputItemPath)
            && ResourceLoader.Exists(bp.OutputItemPath)
            && ResourceLoader.Load<ItemData>(bp.OutputItemPath) is { } item)
        {
            inv.AddItem(item, Mathf.Max(1, bp.OutputQuantity));
        }

        PlaySfx("loot", 0.04f);
        SavePlayerState(player);
        return true;
    }

    public void DepositSlotToStash(Node player, int backpackSlotIndex)
    {
        InventoryComponent? inv = player.GetNodeOrNull<InventoryComponent>("InventoryComponent");
        if (inv is null || backpackSlotIndex < 0 || backpackSlotIndex >= inv.Slots.Count)
        {
            return;
        }

        InventorySlot slot = inv.Slots[backpackSlotIndex];
        if (string.IsNullOrEmpty(slot.Item.ResourcePath))
        {
            return;
        }

        SavedItemEntry? existing = Data.Stash.FirstOrDefault(e => e.ResourcePath == slot.Item.ResourcePath);
        if (existing is not null)
        {
            existing.Quantity += slot.Quantity;
        }
        else
        {
            Data.Stash.Add(new SavedItemEntry { ResourcePath = slot.Item.ResourcePath, Quantity = slot.Quantity });
        }

        inv.DropSlot(backpackSlotIndex);
        SavePlayerState(player);
        EmitSignal(SignalName.StashChanged);
    }

    public void WithdrawStashToBackpack(Node player, int stashIndex)
    {
        InventoryComponent? inv = player.GetNodeOrNull<InventoryComponent>("InventoryComponent");
        if (inv is null || stashIndex < 0 || stashIndex >= Data.Stash.Count)
        {
            return;
        }

        SavedItemEntry entry = Data.Stash[stashIndex];
        if (!ResourceLoader.Exists(entry.ResourcePath) || ResourceLoader.Load<ItemData>(entry.ResourcePath) is not { } item)
        {
            return;
        }

        int leftover = inv.AddItem(item, entry.Quantity);
        if (leftover <= 0)
        {
            Data.Stash.RemoveAt(stashIndex);
        }
        else
        {
            entry.Quantity = leftover;
        }

        SavePlayerState(player);
        EmitSignal(SignalName.StashChanged);
    }

    public void TravelToScene(string scenePath, Node? player = null)
    {
        if (player is not null)
        {
            SavePlayerState(player);
        }

        GetTree().Paused = false;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, scenePath);
    }

    public void RespawnInSafeZone(Node player, bool dropRaidLoot)
    {
        if (dropRaidLoot)
        {
            Data.Backpack.Clear();
            player.GetNodeOrNull<InventoryComponent>("InventoryComponent")?.Clear();
        }
        Data.Health = 100f;
        HasSavedState = true;
        SaveToDisk();
        GetTree().Paused = false;
        GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/safe_zone.tscn");
    }

    public void SaveToDisk()
    {
        try
        {
            string json = JsonSerializer.Serialize(Data, new JsonSerializerOptions { WriteIndented = true });
            using FileAccess? file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            file?.StoreString(json);
        }
        catch (System.Exception ex)
        {
            GD.PushWarning($"Failed to save game data: {ex.Message}");
        }
    }

    public void LoadFromDisk()
    {
        if (!FileAccess.FileExists(SavePath))
        {
            HasSavedState = false;
            return;
        }

        try
        {
            using FileAccess? file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            if (file is null)
            {
                return;
            }
            SaveData? loaded = JsonSerializer.Deserialize<SaveData>(file.GetAsText());
            if (loaded is not null)
            {
                Data = loaded;
                HasSavedState = true;
            }
        }
        catch (System.Exception ex)
        {
            GD.PushWarning($"Failed to load save data: {ex.Message}");
        }
    }
}
