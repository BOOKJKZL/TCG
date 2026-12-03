using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

public enum LocalSaveLoadStatus
{
    Empty,
    Loaded,
    Migrated,
    RecoveredFromBackup,
    Unrecoverable
}

public enum LocalSaveWriteStage
{
    TemporaryDurable,
    BackupCreated,
    ActiveReplaced
}

public sealed class LocalSaveLoadResult
{
    internal LocalSaveLoadResult(
        InventoryData data,
        LocalSaveLoadStatus status,
        string diagnosticCode,
        long revision,
        IReadOnlyList<OpeningPresentationReceipt> openingPresentations = null)
    {
        Data = data ?? new InventoryData();
        Status = status;
        DiagnosticCode = diagnosticCode ?? "SAVE_UNKNOWN";
        Revision = revision;
        OpeningPresentations = openingPresentations ?? Array.Empty<OpeningPresentationReceipt>();
    }

    public InventoryData Data { get; }
    public LocalSaveLoadStatus Status { get; }
    public string DiagnosticCode { get; }
    public long Revision { get; }
    internal IReadOnlyList<OpeningPresentationReceipt> OpeningPresentations { get; }
    public bool CanSave => Status != LocalSaveLoadStatus.Unrecoverable;
}

public sealed class LocalSaveException : Exception
{
    public LocalSaveException(string diagnosticCode, string message)
        : base(message)
    {
        DiagnosticCode = diagnosticCode;
    }

    public LocalSaveException(string diagnosticCode, string message, Exception innerException)
        : base(message, innerException)
    {
        DiagnosticCode = diagnosticCode;
    }

    public string DiagnosticCode { get; }
}

public sealed class OpeningPresentationReceipt
{
    [JsonProperty]
    public string TransactionId { get; internal set; }
    [JsonProperty]
    public IReadOnlyList<OpeningPresentationPack> Packs { get; internal set; }

    public OpeningHistoryData GetMatchingOpening(InventoryData data)
    {
        if (data.OpeningHistory.Count == 0)
            return null;
        OpeningHistoryData opening = data.OpeningHistory[data.OpeningHistory.Count - 1];
        return Matches(data, opening, true) ? opening : null;
    }

    internal bool Matches(InventoryData data, OpeningHistoryData opening, bool requireCurrentOrdinal)
    {
        if (!string.Equals(TransactionId, opening.TransactionId, StringComparison.Ordinal) ||
            Packs == null || Packs.Count != opening.ProductCount || Packs.Count == 0 ||
            !data.PacksOpened.TryGetValue(opening.ProductId, out int total))
            return false;
        int lastOrdinal = Packs[Packs.Count - 1]?.Ordinal ?? 0;
        if (lastOrdinal < Packs.Count || lastOrdinal > total ||
            (requireCurrentOrdinal && lastOrdinal != total))
            return false;

        int cards = 0;
        int newCards = 0;
        var previousAwards = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int index = 0; index < Packs.Count; index++)
        {
            OpeningPresentationPack pack = Packs[index];
            if (pack?.Cards == null || pack.Cards.Count == 0 ||
                pack.Ordinal != lastOrdinal - Packs.Count + index + 1)
                return false;
            foreach (OpeningPresentationCard card in pack.Cards)
            {
                if (card == null || string.IsNullOrWhiteSpace(card.PrintingId) || card.PreviousCount < 0 ||
                    !data.Cards.TryGetValue(card.PrintingId, out int owned) || card.PreviousCount >= owned ||
                    (previousAwards.TryGetValue(card.PrintingId, out int previous) && card.PreviousCount != previous + 1))
                    return false;
                previousAwards[card.PrintingId] = card.PreviousCount;
                if (card.PreviousCount == 0)
                    newCards++;
                cards++;
            }
        }

        return cards == opening.CardCount && newCards == opening.NewPrintingCount;
    }
}

public sealed class OpeningPresentationPack
{
    [JsonProperty]
    public int Ordinal { get; internal set; }
    [JsonProperty]
    public IReadOnlyList<OpeningPresentationCard> Cards { get; internal set; }
}

public sealed class OpeningPresentationCard
{
    [JsonProperty]
    public string PrintingId { get; internal set; }
    [JsonProperty]
    public int PreviousCount { get; internal set; }
}

public static class LocalSaveService
{
    public const int SaveSchemaVersion = 1;
    public const int ContentSchemaVersion = 2;
    public const int RuleSchemaVersion = 1;
    public const string SaveNamespace = "universal-gacha-simulator/local-save";
    public const int MaximumSaveBytes = 16 * 1024 * 1024;

    private const string FileName = "save.json";
    private const string TemporarySuffix = ".tmp";
    private const string BackupSuffix = ".backup";
    private const string CorruptSuffix = ".corrupt";
    private static bool automaticSaveEnabled = true;

#if UNITY_EDITOR
    internal static string DefaultPathOverride;
#endif

    public static bool IsAutomaticSaveEnabled => automaticSaveEnabled;

    public static void Save(InventoryData data)
    {
        if (data == null && automaticSaveEnabled)
            return;
        try
        {
            Commit(data);
        }
        catch (Exception)
        {
            // Lifecycle saves are best effort. Commit has already recorded the failure.
        }
    }

    public static void Commit(InventoryData data) => Commit(data, null);

    internal static void Commit(InventoryData data, OpeningPresentationReceipt openingPresentation) =>
        Commit(data, openingPresentation, null);

    public static void CommitCloudChoice(
        InventoryData data, IReadOnlyList<OpeningPresentationReceipt> originalOpeningHistory) =>
        Commit(data, null, originalOpeningHistory);

    private static void Commit(
        InventoryData data, OpeningPresentationReceipt openingPresentation,
        IReadOnlyList<OpeningPresentationReceipt> originalOpeningHistory)
    {
        if (!automaticSaveEnabled)
        {
            const string message = "Automatic local save remains disabled until an explicit recovery succeeds.";
            LocalDiagnosticLogStore.TryAppendDefault("save", "SAVE_WRITE_BLOCKED", message);
            throw new LocalSaveException("SAVE_WRITE_BLOCKED", message);
        }

        try
        {
            SaveToPath(DefaultPath(), data, null, false, openingPresentation, originalOpeningHistory);
        }
        catch (Exception exception)
        {
            const string message = "The local save could not be written safely.";
            string code = (exception as LocalSaveException)?.DiagnosticCode ?? "SAVE_WRITE_IO_FAILED";
            LocalDiagnosticLogStore.TryAppendDefault("save", code, message);
            Debug.LogWarning($"Local save was not written. Diagnostic code: {code}.");
            if (exception is IOException || exception is UnauthorizedAccessException)
                throw new LocalSaveException(code, message, exception);
            throw;
        }
    }

    public static InventoryData Load()
    {
        return LoadDetailed().Data;
    }

    public static OpeningPresentationReceipt ReadOpeningPresentation()
    {
        LocalSaveLoadResult local = LoadFromPath(DefaultPath());
        return local.OpeningPresentations.LastOrDefault(receipt => receipt.GetMatchingOpening(local.Data) != null);
    }

    public static IReadOnlyList<OpeningPresentationReceipt> ReadOpeningPresentationHistory() =>
        LoadFromPath(DefaultPath()).OpeningPresentations;

    public static LocalSaveLoadResult LoadDetailed()
    {
        LocalSaveLoadResult result = LoadFromPath(DefaultPath());
        automaticSaveEnabled = result.CanSave;
        if (!result.CanSave)
        {
            LocalDiagnosticLogStore.TryAppendDefault(
                "save",
                result.DiagnosticCode,
                "The local save could not be validated; automatic overwrite is disabled.");
            Debug.LogWarning($"Local save validation failed. Diagnostic code: {result.DiagnosticCode}.");
        }
        return result;
    }

    public static LocalSaveLoadResult LoadFromPath(string path)
    {
        ValidatePath(path);
        string fullPath = Path.GetFullPath(path);
        try
        {
            RecoverInterruptedWrite(fullPath);
        }
        catch (Exception)
        {
            return Unrecoverable("SAVE_INTERRUPTED_RECOVERY_FAILED");
        }

        if (!File.Exists(fullPath))
            return new LocalSaveLoadResult(new InventoryData(), LocalSaveLoadStatus.Empty, "SAVE_EMPTY", 0);

        try
        {
            ParsedSave active = ReadAndValidate(fullPath);
            return new LocalSaveLoadResult(
                active.Data,
                active.RequiresMigration ? LocalSaveLoadStatus.Migrated : LocalSaveLoadStatus.Loaded,
                active.RequiresMigration ? "SAVE_MIGRATION_REQUIRED" : "SAVE_LOADED",
                active.Revision,
                active.OpeningPresentations);
        }
        catch (LocalSaveException activeException)
        {
            string backupPath = fullPath + BackupSuffix;
            if (!File.Exists(backupPath))
                return Unrecoverable(activeException.DiagnosticCode);

            try
            {
                ParsedSave backup = ReadAndValidate(backupPath);
                QuarantineAndRestore(fullPath, backupPath);
                LocalDiagnosticLogStore.TryAppendDefault(
                    "save",
                    "SAVE_BACKUP_RESTORED",
                    "The active local save failed validation and the last verified backup was restored.");
                return new LocalSaveLoadResult(
                    backup.Data,
                    LocalSaveLoadStatus.RecoveredFromBackup,
                    "SAVE_BACKUP_RESTORED",
                    backup.Revision,
                    backup.OpeningPresentations);
            }
            catch (Exception)
            {
                return Unrecoverable("SAVE_ACTIVE_AND_BACKUP_INVALID");
            }
        }
        catch (Exception)
        {
            return Unrecoverable("SAVE_READ_IO_FAILED");
        }
    }

    public static long SaveToPath(string path, InventoryData data)
    {
        return SaveToPath(path, data, null);
    }

    public static long SaveToPath(
        string path,
        InventoryData data,
        Action<LocalSaveWriteStage> afterStage)
    {
        return SaveToPath(path, data, afterStage, false);
    }

    public static void CommitRecovery(InventoryData data)
    {
        SaveToPath(DefaultPath(), data, null, true);
        automaticSaveEnabled = true;
    }

    private static long SaveToPath(
        string path, InventoryData data, Action<LocalSaveWriteStage> afterStage, bool explicitRecovery,
        OpeningPresentationReceipt openingPresentation = null,
        IReadOnlyList<OpeningPresentationReceipt> originalOpeningHistory = null)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        ValidatePath(path);
        string fullPath = Path.GetFullPath(path);
        LocalSaveLoadResult existing = LoadFromPath(fullPath);
        if (!existing.CanSave && (!explicitRecovery ||
            existing.DiagnosticCode == "SAVE_READ_IO_FAILED" ||
            existing.DiagnosticCode == "SAVE_INTERRUPTED_RECOVERY_FAILED"))
        {
            throw new LocalSaveException(
                "SAVE_OVERWRITE_BLOCKED",
                "An invalid local save must be recovered before it can be replaced.");
        }
        if (existing.Revision == long.MaxValue)
            throw new LocalSaveException("SAVE_REVISION_EXHAUSTED", "The local save revision cannot advance.");

        long revision = existing.Revision + 1;
        InventorySnapshot snapshot = InventorySnapshotMigrator.Migrate(data.ToSnapshot());
        InventorySnapshotValidator.Validate(snapshot);
        string payloadJson = JsonConvert.SerializeObject(snapshot, Formatting.None);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(payloadJson);
        IReadOnlyList<OpeningPresentationReceipt> existingOpeningHistory = existing.OpeningPresentations;
        if (originalOpeningHistory?.Count > 0)
            existingOpeningHistory = originalOpeningHistory.Concat(existingOpeningHistory).ToArray();
        List<OpeningPresentationReceipt> presentations = explicitRecovery
            ? new List<OpeningPresentationReceipt>()
            : MatchOpeningPresentations(data, existingOpeningHistory, openingPresentation);
        var envelope = new LocalSaveEnvelope
        {
            SaveSchemaVersion = SaveSchemaVersion,
            Namespace = SaveNamespace,
            Revision = revision,
            SavedAtUtcTicks = DateTime.UtcNow.Ticks,
            ContentSchemaVersion = ContentSchemaVersion,
            RuleSchemaVersion = RuleSchemaVersion,
            PayloadVersion = snapshot.Version,
            PayloadSha256 = Sha256(payloadBytes),
            PayloadJson = payloadJson,
            // Keep a top-level v4 mirror so the previous application version can
            // still deserialize save.json during an application rollback.
            Version = snapshot.Version,
            Cards = snapshot.Cards,
            PacksOpened = snapshot.PacksOpened,
            UnseenPrintings = snapshot.UnseenPrintings,
            OpeningHistory = snapshot.OpeningHistory,
            ProductsOpenedByLanguage = snapshot.ProductsOpenedByLanguage,
            ProductsOpenedBySet = snapshot.ProductsOpenedBySet,
            CardsDrawnByRarity = snapshot.CardsDrawnByRarity,
            Gold = snapshot.Gold,
            LastModifiedUtcTicks = snapshot.LastModifiedUtcTicks
        };
        string envelopeJson;
        while (true)
        {
            envelope.OpeningPresentation = presentations.Count == 0 ? null : WriteOpeningPresentations(presentations);
            envelopeJson = JsonConvert.SerializeObject(envelope, Formatting.Indented);
            if (Encoding.UTF8.GetByteCount(envelopeJson) <= MaximumSaveBytes || presentations.Count == 0)
                break;
            presentations.RemoveAt(0);
        }
        if (Encoding.UTF8.GetByteCount(envelopeJson) > MaximumSaveBytes)
        {
            throw new LocalSaveException(
                "SAVE_SIZE_LIMIT_EXCEEDED",
                "The local save exceeds the safe size limit.");
        }

        if (!existing.CanSave)
        {
            // Keep the unreadable inputs before an explicit recovery replaces either file.
            WriteAtomic(fullPath, envelopeJson, stage =>
            {
                if (stage != LocalSaveWriteStage.TemporaryDurable) return;
                ArchiveCorruptFile(fullPath);
                ArchiveCorruptFile(fullPath + BackupSuffix);
            });
        }
        else
            WriteAtomic(fullPath, envelopeJson, afterStage);
        return revision;
    }

    private static void ArchiveCorruptFile(string path)
    {
        if (!File.Exists(path)) return;
        string archive = path + CorruptSuffix;
        if (File.Exists(archive)) archive += "." + Guid.NewGuid().ToString("N");
        File.Copy(path, archive, false);
    }

    public static void ResumeAutomaticSaveAfterRecovery()
    {
        automaticSaveEnabled = true;
    }

    internal static void WriteAtomic(string path, string text)
    {
        WriteAtomic(path, text, null);
    }

    public static void WriteAtomic(
        string path,
        string text,
        Action<LocalSaveWriteStage> afterStage)
    {
        ValidatePath(path);
        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);
        string temporaryPath = fullPath + TemporarySuffix;
        string backupPath = fullPath + BackupSuffix;
        bool hadActive = File.Exists(fullPath);
        bool backupCreated = false;
        bool activeReplaced = false;

        try
        {
            DeleteExactFileIfPresent(temporaryPath);
            WriteDurable(temporaryPath, text ?? string.Empty);
            afterStage?.Invoke(LocalSaveWriteStage.TemporaryDurable);

            if (hadActive)
            {
                DeleteExactFileIfPresent(backupPath);
                File.Move(fullPath, backupPath);
                backupCreated = true;
                afterStage?.Invoke(LocalSaveWriteStage.BackupCreated);
            }

            File.Move(temporaryPath, fullPath);
            activeReplaced = true;
            afterStage?.Invoke(LocalSaveWriteStage.ActiveReplaced);
            // Keep the previous verified active file as the rollback backup.
        }
        catch
        {
            try
            {
                if (hadActive && backupCreated && File.Exists(backupPath))
                    File.Copy(backupPath, fullPath, true);
                else if (!hadActive && activeReplaced && File.Exists(fullPath))
                    File.Delete(fullPath);
            }
            finally
            {
                DeleteExactFileIfPresent(temporaryPath);
            }
            throw;
        }
    }

    private static ParsedSave ReadAndValidate(string path)
    {
        long length = new FileInfo(path).Length;
        if (length <= 0 || length > MaximumSaveBytes)
            throw new LocalSaveException("SAVE_SIZE_INVALID", "The local save size is invalid.");

        JObject root;
        try
        {
            root = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (Exception exception)
        {
            throw new LocalSaveException("SAVE_JSON_INVALID", "The local save is not valid JSON.", exception);
        }

        if (root.TryGetValue(nameof(LocalSaveEnvelope.SaveSchemaVersion), StringComparison.Ordinal, out _))
            return ReadEnvelope(root);
        if (root.TryGetValue(nameof(InventorySnapshot.Version), StringComparison.Ordinal, out _))
            return ReadRawSnapshot(root);
        if (root.TryGetValue(nameof(LegacyInventoryData.Gold), StringComparison.Ordinal, out JToken goldToken) &&
            goldToken.Type == JTokenType.Integer)
        {
            int gold = goldToken.Value<int>();
            if (gold < 0)
                throw new LocalSaveException("SAVE_LEGACY_INVALID", "The legacy save contains invalid currency.");
            return new ParsedSave(new InventoryData { Gold = gold }, 0, true);
        }

        throw new LocalSaveException("SAVE_FORMAT_UNKNOWN", "The local save format is not recognized.");
    }

    private static ParsedSave ReadEnvelope(JObject root)
    {
        LocalSaveEnvelope envelope;
        try
        {
            envelope = root.ToObject<LocalSaveEnvelope>();
        }
        catch (Exception exception)
        {
            throw new LocalSaveException("SAVE_ENVELOPE_INVALID", "The local save envelope is invalid.", exception);
        }
        if (envelope == null || envelope.SaveSchemaVersion != SaveSchemaVersion)
            throw new LocalSaveException("SAVE_SCHEMA_UNSUPPORTED", "The local save schema is not supported.");
        if (!string.Equals(envelope.Namespace, SaveNamespace, StringComparison.Ordinal))
            throw new LocalSaveException("SAVE_NAMESPACE_MISMATCH", "The local save belongs to another namespace.");
        if (envelope.Revision <= 0 || envelope.SavedAtUtcTicks <= 0 ||
            envelope.SavedAtUtcTicks > DateTime.MaxValue.Ticks)
        {
            throw new LocalSaveException("SAVE_METADATA_INVALID", "The local save metadata is invalid.");
        }
        if (envelope.ContentSchemaVersion != ContentSchemaVersion ||
            envelope.RuleSchemaVersion != RuleSchemaVersion)
        {
            throw new LocalSaveException("SAVE_COMPATIBILITY_UNSUPPORTED", "The local save compatibility contract is not supported.");
        }
        if (envelope.PayloadVersion < InventorySnapshotMigrator.MinimumSupportedVersion ||
            envelope.PayloadVersion > InventorySnapshotMigrator.CurrentVersion ||
            string.IsNullOrWhiteSpace(envelope.PayloadJson))
        {
            throw new LocalSaveException("SAVE_PAYLOAD_VERSION_UNSUPPORTED", "The local save payload version is not supported.");
        }

        byte[] payloadBytes = Encoding.UTF8.GetBytes(envelope.PayloadJson);
        if (!FixedTimeEquals(envelope.PayloadSha256, Sha256(payloadBytes)))
            throw new LocalSaveException("SAVE_CHECKSUM_MISMATCH", "The local save checksum does not match its payload.");

        InventorySnapshot legacyMirror;
        try
        {
            legacyMirror = root.ToObject<InventorySnapshot>();
            string mirrorJson = JsonConvert.SerializeObject(legacyMirror, Formatting.None);
            if (!FixedTimeEquals(envelope.PayloadSha256, Sha256(Encoding.UTF8.GetBytes(mirrorJson))))
            {
                throw new LocalSaveException(
                    "SAVE_LEGACY_MIRROR_MISMATCH",
                    "The rollback-compatible save mirror does not match its verified payload.");
            }
        }
        catch (LocalSaveException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new LocalSaveException(
                "SAVE_LEGACY_MIRROR_INVALID",
                "The rollback-compatible save mirror is invalid.",
                exception);
        }

        InventorySnapshot snapshot;
        try
        {
            snapshot = JsonConvert.DeserializeObject<InventorySnapshot>(envelope.PayloadJson);
        }
        catch (Exception exception)
        {
            throw new LocalSaveException("SAVE_PAYLOAD_INVALID", "The local save payload is invalid.", exception);
        }
        if (snapshot == null || snapshot.Version != envelope.PayloadVersion)
            throw new LocalSaveException("SAVE_PAYLOAD_VERSION_MISMATCH", "The local save payload version does not match its envelope.");
        try
        {
            int sourceVersion = snapshot.Version;
            InventoryData data = InventoryData.FromSnapshot(snapshot);
            return new ParsedSave(data, envelope.Revision, sourceVersion != InventorySnapshotMigrator.CurrentVersion,
                ReadOpeningPresentations(envelope.OpeningPresentation, data));
        }
        catch (Exception exception)
        {
            throw new LocalSaveException("SAVE_PAYLOAD_UNSUPPORTED", "The local save payload cannot be migrated.", exception);
        }
    }

    private static List<OpeningPresentationReceipt> MatchOpeningPresentations(
        InventoryData data, IReadOnlyList<OpeningPresentationReceipt> existing, OpeningPresentationReceipt added = null)
    {
        var indexed = new Dictionary<string, OpeningPresentationReceipt>(StringComparer.Ordinal);
        foreach (OpeningPresentationReceipt receipt in existing)
        {
            if (!string.IsNullOrEmpty(receipt?.TransactionId))
                indexed[receipt.TransactionId] = receipt;
        }
        if (added?.GetMatchingOpening(data) != null)
            indexed[added.TransactionId] = added;

        var result = new List<OpeningPresentationReceipt>();
        for (int index = 0; index < data.OpeningHistory.Count; index++)
        {
            OpeningHistoryData opening = data.OpeningHistory[index];
            if (indexed.TryGetValue(opening.TransactionId, out OpeningPresentationReceipt entry) &&
                entry.Matches(data, opening, index == data.OpeningHistory.Count - 1))
                result.Add(entry);
        }
        return result;
    }

    private static JObject WriteOpeningPresentations(IReadOnlyList<OpeningPresentationReceipt> receipts)
    {
        string json = JsonConvert.SerializeObject(receipts, Formatting.None);
        return new JObject
        {
            ["Version"] = 2,
            ["Payload"] = json,
            ["Sha256"] = Sha256(Encoding.UTF8.GetBytes(json))
        };
    }

    private static IReadOnlyList<OpeningPresentationReceipt> ReadOpeningPresentations(JToken value, InventoryData data)
    {
        if (!(value is JObject block) || block["Version"]?.Type != JTokenType.Integer ||
            block["Payload"]?.Type != JTokenType.String || block["Sha256"]?.Type != JTokenType.String)
            return Array.Empty<OpeningPresentationReceipt>();

        string version = block["Version"].ToString(Formatting.None);
        string json = block.Value<string>("Payload");
        if (!FixedTimeEquals(block.Value<string>("Sha256"), Sha256(Encoding.UTF8.GetBytes(json))))
            return Array.Empty<OpeningPresentationReceipt>();
        try
        {
            if (version == "1")
                return MatchOpeningPresentations(data, new[] { JsonConvert.DeserializeObject<OpeningPresentationReceipt>(json) });
            if (version == "2")
            {
                var receipts = JsonConvert.DeserializeObject<List<OpeningPresentationReceipt>>(json);
                if (receipts != null && receipts.Count <= 250)
                    return MatchOpeningPresentations(data, receipts);
            }
        }
        catch (JsonException)
        {
            // Opening details are optional even when the inventory is fully readable.
        }
        return Array.Empty<OpeningPresentationReceipt>();
    }

    private static ParsedSave ReadRawSnapshot(JObject root)
    {
        try
        {
            InventorySnapshot snapshot = root.ToObject<InventorySnapshot>();
            InventoryData data = InventoryData.FromSnapshot(snapshot);
            // Any raw snapshot is migrated to the envelope on its next save.
            return new ParsedSave(data, 0, true);
        }
        catch (Exception exception)
        {
            throw new LocalSaveException("SAVE_SNAPSHOT_UNSUPPORTED", "The inventory snapshot cannot be migrated.", exception);
        }
    }

    private static void RecoverInterruptedWrite(string path)
    {
        string temporaryPath = path + TemporarySuffix;
        string backupPath = path + BackupSuffix;
        if (!File.Exists(path) && File.Exists(backupPath))
            File.Copy(backupPath, path, false);
        DeleteExactFileIfPresent(temporaryPath);
    }

    private static void QuarantineAndRestore(string path, string backupPath)
    {
        string corruptPath = path + CorruptSuffix;
        if (File.Exists(corruptPath))
            corruptPath += "." + DateTime.UtcNow.Ticks;
        File.Move(path, corruptPath);
        try
        {
            File.Copy(backupPath, path, false);
        }
        catch
        {
            if (!File.Exists(path) && File.Exists(corruptPath))
                File.Move(corruptPath, path);
            throw;
        }
    }

    private static void WriteDurable(string path, string text)
    {
        byte[] bytes = new UTF8Encoding(false).GetBytes(text);
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }

    private static void DeleteExactFileIfPresent(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static LocalSaveLoadResult Unrecoverable(string code)
    {
        return new LocalSaveLoadResult(new InventoryData(), LocalSaveLoadStatus.Unrecoverable, code, 0);
    }

    private static string DefaultPath()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(DefaultPathOverride))
            return DefaultPathOverride;
#endif
        return Path.Combine(Application.persistentDataPath, FileName);
    }

    private static void ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("A save path is required.", nameof(path));
    }

    private static string Sha256(byte[] bytes)
    {
        using (SHA256 algorithm = SHA256.Create())
            return BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
    }

    private static bool FixedTimeEquals(string expected, string actual)
    {
        if (string.IsNullOrWhiteSpace(expected) || expected.Length != actual.Length)
            return false;
        int difference = 0;
        for (int index = 0; index < actual.Length; index++)
            difference |= char.ToLowerInvariant(expected[index]) ^ actual[index];
        return difference == 0;
    }

    [Serializable]
    private sealed class LocalSaveEnvelope
    {
        public int SaveSchemaVersion;
        public string Namespace;
        public long Revision;
        public long SavedAtUtcTicks;
        public int ContentSchemaVersion;
        public int RuleSchemaVersion;
        public int PayloadVersion;
        public string PayloadSha256;
        public string PayloadJson;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public JToken OpeningPresentation;
        public int Version;
        public List<InventoryEntry> Cards;
        public List<InventoryEntry> PacksOpened;
        public List<string> UnseenPrintings;
        public List<OpeningHistorySnapshot> OpeningHistory;
        public List<InventoryEntry> ProductsOpenedByLanguage;
        public List<InventoryEntry> ProductsOpenedBySet;
        public List<InventoryEntry> CardsDrawnByRarity;
        public int Gold;
        public long LastModifiedUtcTicks;
    }

    [Serializable]
    private sealed class LegacyInventoryData
    {
        public int Gold;
    }

    private sealed class ParsedSave
    {
        public ParsedSave(InventoryData data, long revision, bool requiresMigration,
            IReadOnlyList<OpeningPresentationReceipt> openingPresentations = null)
        {
            Data = data;
            Revision = revision;
            RequiresMigration = requiresMigration;
            OpeningPresentations = openingPresentations;
        }

        public InventoryData Data { get; }
        public long Revision { get; }
        public bool RequiresMigration { get; }
        public IReadOnlyList<OpeningPresentationReceipt> OpeningPresentations { get; }
    }
}
