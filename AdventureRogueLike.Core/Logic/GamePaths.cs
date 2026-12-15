using System;
using System.IO;

namespace AdventureRogueLikeForm.Logic
{
    /// <summary>
    /// Every folder the game reads from or writes to, in one place.
    /// The old WinForms game keeps everything next to the .exe (the defaults below).
    /// The Godot game sets <see cref="UserDir"/> to Godot's own user folder at startup,
    /// so saves and settings go where Godot games normally keep them.
    /// </summary>
    public static class GamePaths
    {
        /// <summary>Folder holding the game data files (spells.json, talents.json, ...).</summary>
        public static string DataDir { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");

        /// <summary>Folder for things the player creates: saves and settings files.</summary>
        public static string UserDir { get; set; } = AppDomain.CurrentDomain.BaseDirectory;

        /// <summary>Folder holding the save slots.</summary>
        public static string SaveDir => Path.Combine(UserDir, "Saves");

        /// <summary>Full path of one data file, e.g. DataFile("spells.json").</summary>
        public static string DataFile(string fileName) => Path.Combine(DataDir, fileName);

        /// <summary>Full path of a file in the user folder, e.g. UserFile("audio_settings.json").</summary>
        public static string UserFile(string fileName) => Path.Combine(UserDir, fileName);

        /// <summary>The save file for slot 1, 2, 3...</summary>
        public static string SaveSlotFile(int slot) => Path.Combine(SaveDir, $"saveslot{slot}.arlsave.json");

        /// <summary>The single save file used before save slots existed.</summary>
        public static string LegacySaveFile => Path.Combine(SaveDir, "savegame.arlsave.json");
    }
}
