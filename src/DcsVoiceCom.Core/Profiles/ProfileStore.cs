using DcsVoiceCom.DcsHook;

namespace DcsVoiceCom.Profiles;

/// <summary>Loads and saves profiles from a folder (%LOCALAPPDATA%\DcsVoiceCom\profiles by default).</summary>
public sealed class ProfileStore
{
    public const string CommonProfileName = "common";

    /// <summary>Server profiles are stored as server-&lt;name&gt;.json.</summary>
    public const string ServerPrefix = "server-";

    public static bool IsServerProfile(string name) => name.StartsWith(ServerPrefix, StringComparison.OrdinalIgnoreCase);

    public static bool IsCommon(string name) => name.Equals(CommonProfileName, StringComparison.OrdinalIgnoreCase);

    public ProfileStore(string directory) => Directory = directory;

    public string Directory { get; }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DcsVoiceCom", "profiles");

    public string PathFor(string aircraft) => Path.Combine(Directory, FileNameFor(aircraft));

    public static string FileNameFor(string aircraft)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(aircraft.Select(c => invalid.Contains(c) || c is '/' or '\\' or ':' ? '_' : c).ToArray());
        return safe + ".json";
    }

    /// <summary>Aircraft profiles: every file but common and the server profiles.</summary>
    public IReadOnlyList<string> List() => AllNames().Where(n => !IsCommon(n) && !IsServerProfile(n)).ToList();

    /// <summary>Server profile names, with their "server-" prefix.</summary>
    public IReadOnlyList<string> ListServerProfiles() => AllNames().Where(IsServerProfile).ToList();

    private IEnumerable<string> AllNames() =>
        System.IO.Directory.Exists(Directory)
            ? System.IO.Directory.EnumerateFiles(Directory, "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .OfType<string>()
                .Order(StringComparer.OrdinalIgnoreCase)
            : [];

    /// <summary>
    /// The server profiles whose <c>servers</c> match the session, loaded, in name order. Files that can't be read
    /// are skipped and reported in <paramref name="problems"/>.
    /// </summary>
    public IReadOnlyList<Profile> MatchingServerProfiles(DcsSession? session, List<string>? problems = null) =>
        session is null || !session.OnServer
            ? []
            : ListServerProfiles()
                .Select(name => TryLoadServerProfile(name, problems))
                .OfType<Profile>()
                .Where(p => ServerPattern.MatchesAny(p.Servers, session))
                .ToList();

    /// <summary>A server profile, named after its file; null (reported in <paramref name="problems"/>) when it can't be read.</summary>
    public Profile? TryLoadServerProfile(string name, List<string>? problems = null)
    {
        try
        {
            var profile = TryLoad(name);
            if (profile != null) profile.Aircraft = name;
            return profile;
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            problems?.Add($"Could not read server profile {name}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Longest label a cleaned server profile name keeps.</summary>
    public const int MaxServerLabelLength = 40;

    /// <summary>
    /// A server profile label that reads well: letters, digits, spaces and <c>- _ . ( )</c> stay; anything else
    /// (brackets, <c>|</c>, <c>*</c>, symbols, emoji) becomes a space. Spaces are collapsed and the result is cut to
    /// <see cref="MaxServerLabelLength"/> characters. Empty when nothing is left.
    /// </summary>
    public static string CleanServerLabel(string label)
    {
        var kept = new string(label.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or '(' or ')' ? c : ' ').ToArray());
        var cleaned = string.Join(' ', kept.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (cleaned.Length > MaxServerLabelLength) cleaned = cleaned[..MaxServerLabelLength].TrimEnd();
        return cleaned.Trim('.', ' '); // Windows drops trailing dots from file names
    }

    /// <summary>
    /// Moves <paramref name="oldName"/>'s file to <paramref name="newName"/>'s. Its content (a server profile's
    /// server list included) stays as it is. False when the new name is taken by another file.
    /// </summary>
    public bool Rename(string oldName, string newName)
    {
        var from = PathFor(oldName);
        var to = PathFor(newName);
        if (string.Equals(from, to, StringComparison.Ordinal)) return true;
        var caseOnly = string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
        if (!caseOnly && File.Exists(to)) return false;
        if (caseOnly)
        {
            // Windows file names ignore case: go through a temporary name so the new spelling sticks.
            var temp = from + ".rename";
            File.Move(from, temp);
            File.Move(temp, to);
        }
        else File.Move(from, to);
        return true;
    }

    public void Delete(string aircraft) => File.Delete(PathFor(aircraft));

    public bool Exists(string aircraft) => File.Exists(PathFor(aircraft));

    /// <summary>
    /// The profile in <paramref name="aircraft"/>'s file, named after that file: a copied or renamed file whose
    /// "aircraft" still says something else must save back to the file it came from.
    /// </summary>
    public Profile? TryLoad(string aircraft)
    {
        var path = PathFor(aircraft);
        if (!File.Exists(path)) return null;
        var profile = ProfileSerializer.Deserialize(File.ReadAllText(path));
        profile.Aircraft = aircraft;
        return profile;
    }

    public void Save(Profile profile)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var path = PathFor(profile.Aircraft);
        var temp = path + ".tmp";
        File.WriteAllText(temp, ProfileSerializer.Serialize(profile));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// The aircraft profile with the server profiles, then common.json, merged under it: a lower layer's command is
    /// added unless a higher one has a command of the same name; keywords are combined.
    /// Order: aircraft &gt; server profiles (in the order given) &gt; common. Returns null when no file exists.
    /// </summary>
    public Profile? LoadMerged(string aircraft, IReadOnlyList<Profile>? serverProfiles = null)
    {
        var own = TryLoad(aircraft);
        var layers = (serverProfiles ?? []).Append(TryLoad(CommonProfileName)).ToList();
        if (own is null && layers.All(l => l is null)) return null;
        return layers.Aggregate(own ?? new Profile { Aircraft = aircraft }, Merge);
    }

    public static Profile Merge(Profile aircraft, Profile? common)
    {
        if (common is null) return aircraft;
        var names = new HashSet<string>(aircraft.Commands.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);
        return new Profile
        {
            Aircraft = aircraft.Aircraft,
            ModuleVersion = aircraft.ModuleVersion,
            Keywords = aircraft.Keywords.Concat(common.Keywords).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Commands = aircraft.Commands.Concat(common.Commands.Where(c => !names.Contains(c.Name))).ToList(),
            Values = MergeValues(aircraft.Values, common.Values),
        };
    }

    /// <summary>Live values by name: the higher layer's wins.</summary>
    private static List<TtsValue>? MergeValues(List<TtsValue>? high, List<TtsValue>? low)
    {
        if (low is not { Count: > 0 }) return high;
        if (high is not { Count: > 0 }) return low;
        var names = new HashSet<string>(high.Select(v => v.Name), StringComparer.OrdinalIgnoreCase);
        return high.Concat(low.Where(v => !names.Contains(v.Name))).ToList();
    }
}
