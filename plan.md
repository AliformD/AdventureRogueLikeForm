# Audio Manager System - Implementation Plan

## Architecture Overview

Four-layer architecture separating concerns:

1. **AudioConfigLoader** - Static JSON loader (mirrors GearLoader/SpellLoader pattern). Reads `Data/audio_config.json` mapping sound role keys to `.mp3` file paths in `Data/Audio/` subfolders.
2. **AudioSettings / AudioSettingsStore** - DTO for volume levels (Master, Music, Combat, UI). Persists to standalone `audio_settings.json` file, separate from save game files (shared across all save slots).
3. **AudioManager** - Singleton owning NAudio playback resources. One `WaveOutEvent` for music, a pool of ~8 `WaveOutEvent` channels for concurrent SFX. Handles volume channels, graceful missing-file fallback, `IDisposable` cleanup.
4. **CombatAudioListener** - `ICombatListener` implementation registered on `CombatEventDispatcher` to react to combat events (dodge, parry, crit, miss, enemy crit) with sounds.

Settings UI is a new `_pnlSettings` panel in MainForm (same pattern as `_pnlRest`, `_pnlShop`), accessible from both startup screen and main menu during gameplay.

---

## Sound Inventory (22 sounds)

### Combat Sounds (AudioChannel.Combat)
| # | SoundRole | Trigger Location |
|---|-----------|-----------------|
| 1 | PlayerDodge | CombatAudioListener: `CombatEventType.Dodge` where `ActorIsPlayer` |
| 2 | PlayerParry | CombatAudioListener: `CombatEventType.Parry` where `ActorIsPlayer` |
| 3 | PlayerCrit | CombatAudioListener: `CombatEventType.CriticalHit` where `ActorIsPlayer` |
| 4 | PlayerMiss | CombatAudioListener: `CombatEventType.SpellMiss` where `ActorIsPlayer` |
| 5 | PlayerHitByCrit | CombatAudioListener: `CombatEventType.CriticalHit` where `TargetIsPlayer == true` |
| 6 | ConditionalSpellReady | CombatForm.UpdateSpellCooldowns(): track `bool[]` prev state, play on false->true transition |

### Music (AudioChannel.Music)
| # | SoundRole | Trigger Location |
|---|-----------|-----------------|
| 7 | PlayerDeathSong | MainForm: post-combat defeat branch, before ShowRunEnd |
| 8 | PlayerLevelUpSong | MainForm: post-combat when `levelAfter > levelBefore` |
| 9 | GameStartSong | MainForm constructor: after `ShowScreen(_pnlStartup)` |
| 10 | LegendaryEnemyEnters | MainForm.DoAdventure(): when legendary combat outcome |
| 11 | EliteEnemyEnters | MainForm.DoAdventure(): when elite combat outcome |
| 12 | BossBattleTheme | MainForm: before boss CombatForm.ShowDialog(), loop=true. Replaces any playing music. Stop after dialog returns. |

### UI Sounds (AudioChannel.UI)
| # | SoundRole | Trigger Location |
|---|-----------|-----------------|
| 13 | EnterRestMenu | MainForm.DoRest(): before ShowScreen(_pnlRest) |
| 14 | LeaveRestMenu | MainForm: all exits from rest screen back to main menu |
| 15 | OpenSettingsMenu | Settings button click handler |
| 16 | UseConsumable | MainForm line ~2107: after InventoryHelper.UseConsumable() |
| 17 | MenuButtonClick | Helper `WireClickSound(Button)` applied to general buttons without specific sounds |
| 18 | SpellButtonUnavailable | CombatForm: when clicking a spell button that's on CD or conditions not met |
| 19 | TooltipHover | MainForm/CombatForm: in MouseEnter handlers that show tooltips (with ~200ms cooldown to prevent spam) |
| 20 | ButtonHover | `WireHoverSound(Button)` helper on buttons without other hover sounds |
| 21 | EquipGear | MainForm: after gear equip logic in inventory |
| 22 | PurchaseItem | MainForm: shop buy handlers + spell purchase handler |

---

## Volume System

- Effective volume = `MasterVolume * ChannelVolume` (both 0.0-1.0)
- Each `WaveOutEvent.Volume` set to effective volume for its channel
- When any slider changes, update all active outputs for that channel
- Settings panel has 4 `TrackBar` sliders (0-100): Master, Music, Combat, UI
- Changes auto-save to `audio_settings.json` on slider move

---

## New Files to Create

| File | Purpose |
|------|---------|
| `Logic/SoundRole.cs` | `SoundRole` enum (22 values) + `AudioChannel` enum (Combat, Music, UI) + mapping method |
| `Logic/AudioConfigLoader.cs` | Static cached loader, reads `audio_config.json` → `Dictionary<SoundRole, string>` |
| `Logic/AudioSettings.cs` | `AudioSettingsDto` class + `AudioSettingsStore` static load/save |
| `Logic/AudioManager.cs` | Singleton: NAudio playback engine, SFX pool, music channel, volume control, IDisposable |
| `Logic/Listeners/CombatAudioListener.cs` | ICombatListener for combat sound events |
| `Data/audio_config.json` | JSON mapping SoundRole names to relative file paths |
| `Data/Audio/Combat/` | Directory for combat .mp3 files |
| `Data/Audio/Music/` | Directory for music .mp3 files |
| `Data/Audio/UI/` | Directory for UI .mp3 files |

## Existing Files to Modify

| File | Changes |
|------|---------|
| `AdventureRogueLikeForm.csproj` | Add `NAudio` NuGet package + `CopyToOutputDirectory` for `audio_config.json` + Audio folder |
| `User interface/MainForm.cs` | Add `_pnlSettings` panel with volume sliders, replace settings stub, wire all UI sound triggers (~15 insertion points), initialize/dispose AudioManager |
| `User interface/CombatForm.cs` | Register CombatAudioListener, conditional spell ready detection with prev-state tracking, unavailable spell click sound |
| `Logic/CombatEngine.cs` | Register `CombatAudioListener` alongside existing listeners (~1 line) |

---

## Implementation Order

| Phase | What | Why |
|-------|------|-----|
| 1 | `.csproj` - add NAudio | Dependency must exist first |
| 2 | `SoundRole.cs` | Enum used by all subsequent files |
| 3 | `audio_config.json` + `AudioConfigLoader.cs` | Data layer before manager |
| 4 | `AudioSettings.cs` | Settings DTO needed by manager |
| 5 | `AudioManager.cs` | Core playback engine |
| 6 | `CombatAudioListener.cs` | Depends on AudioManager + SoundRole |
| 7 | `CombatEngine.cs` modification | Register new listener |
| 8 | `CombatForm.cs` modifications | Conditional spell ready + unavailable spell |
| 9 | `MainForm.cs` - settings panel | Build `_pnlSettings`, replace stub |
| 10 | `MainForm.cs` - sound hooks | Wire all UI/music triggers |
| 11 | Create `Data/Audio/` directories | Folder structure ready for user's .mp3 files |

---

## AudioManager Design Details

```
AudioManager (singleton, IDisposable)
├── Music Channel (1 WaveOutEvent)
│   └── Plays one track at a time, supports loop flag
│   └── PlayMusic() stops current, starts new
│   └── StopMusic() for explicit stop
├── SFX Pool (8 WaveOutEvent channels)
│   └── PlaySound() finds idle channel or steals oldest
│   └── Supports overlapping concurrent effects
├── Volume State
│   └── Master/Music/Combat/UI floats (0.0-1.0)
│   └── Effective = Master × Channel
│   └── SetMasterVolume() / SetChannelVolume() update live outputs
├── Audio Cache (Dictionary<SoundRole, byte[]>)
│   └── First play loads file into memory
│   └── Subsequent plays use cached bytes (no disk I/O)
└── Config (Dictionary<SoundRole, string>)
    └── Loaded once from AudioConfigLoader
    └── Missing files logged, never crash
```

## Settings Panel UI Layout

```
┌─────────────────────────────────┐
│         ⚙ SETTINGS              │
│                                 │
│  Master Volume    ═══●════  80% │
│  Music            ═══●════  60% │
│  Combat Sounds    ═══●════  80% │
│  UI Sounds        ═══●════  70% │
│                                 │
│          [ Back ]               │
└─────────────────────────────────┘
```

- 4 `TrackBar` controls styled to match UITheme dark palette
- Percentage label updates live as slider moves
- Auto-persists to `audio_settings.json` on change
- Accessible from startup screen + main menu "Settings" button
