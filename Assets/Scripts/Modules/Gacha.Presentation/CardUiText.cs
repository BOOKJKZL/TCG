using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Pseudo;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Gacha.Presentation
{
    public static class CardUiText
    {
        public const string TableName = "Card_UI";

        public static readonly IReadOnlyDictionary<string, string> EnglishFallbacks =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["home.brand"] = "Card Collection",
                ["home.pack.choose"] = "Choose a pack",
                ["home.library.installed"] = "Your packs",
                ["home.library.language"] = "Card language · {0}",
                ["home.action.library"] = "Pack library",
                ["home.action.open"] = "Open a pack",
                ["home.action.inspect"] = "View pack",
                ["home.action.previous"] = "Previous",
                ["home.action.next"] = "Next",
                ["home.action.view_all"] = "View all",
                ["home.action.download"] = "Choose content",
                ["home.collection.title"] = "My collection",
                ["home.collection.unavailable"] = "Your collection could not load. Please retry.",
                ["home.empty.packs"] = "Choose your first pack to start collecting.",
                ["home.empty.collection"] = "Your collected cards will appear here.",
                ["home.preview.note"] = "Card preview · Simulated pack",
                ["home.nav.showcase"] = "Home",
                ["home.nav.collection"] = "Collection",
                ["home.nav.pokedex"] = "Pokédex",
                ["home.request.product_unavailable"] = "This pack is no longer available in the selected card language. Choose another pack.",
                ["home.request.printing_unavailable"] = "This card is no longer available. Manage your downloaded content.",
                ["common.action.retry"] = "Retry",
                ["start.title"] = "Universal Gacha Simulator",
                ["start.body"] = "Open simulated packs and build your card collection at your own pace.",
                ["start.action.start"] = "Start",
                ["start.action.loading"] = "Opening home…",
                ["common.navigation.loading"] = "Opening page…",
                ["common.navigation.failed"] = "This page could not open. Please try again.",
                ["common.language.loading"] = "Changing language…",
                ["home.exit.title"] = "Leave the game?",
                ["home.exit.body"] = "Your saved collection will be here when you return.",
                ["home.exit.confirm"] = "Exit",
                ["card.variant.unknown"] = "Other variant",
                ["common.status.loading"] = "Loading…",
                ["common.action.main_menu"] = "Main menu",
                ["common.action.back"] = "Back",
                ["common.action.manage_content"] = "Manage content",
                ["common.action.close"] = "Close",
                ["common.action.cancel"] = "Cancel",
                ["common.action.clear"] = "Clear",
                ["player_error.not_installed.title"] = "Content not installed",
                ["player_error.not_installed.body"] = "Choose a content pack to continue.",
                ["player_error.offline.title"] = "You're offline",
                ["player_error.offline.body"] = "Connect and retry, or continue with downloaded content.",
                ["player_error.update_required.title"] = "Game update required",
                ["player_error.update_required.body"] = "Update the game to get new content. Return to the main menu to keep playing with installed sets.",
                ["player_error.catalog_unsupported.title"] = "Unsupported list format",
                ["player_error.catalog_unsupported.body"] = "This version can't read the new content list format. Return to the main menu to play with installed sets.",
                ["player_error.catalog_corrupt.title"] = "Content list needs attention",
                ["player_error.catalog_corrupt.body"] = "Retry. If this continues, manage your downloaded content.",
                ["player_error.verification_failed.title"] = "Content verification failed",
                ["player_error.verification_failed.body"] = "This content was not installed. Download it again.",
                ["player_error.insufficient_space.title"] = "Not enough storage",
                ["player_error.insufficient_space.body"] = "Free some space or remove downloaded content, then retry.",
                ["player_error.service_unavailable.title"] = "Service unavailable",
                ["player_error.service_unavailable.body"] = "Please retry in a moment.",
                ["player_error.unexpected.title"] = "Couldn't continue",
                ["player_error.unexpected.body"] = "Retry or return to the main menu.",
                ["common.badge.new"] = "NEW",
                ["card_image.error.invalid_path"] = "Invalid image path",
                ["card_image.error.not_installed"] = "Image not installed",
                ["card_image.error.verification_failed"] = "Image verification failed",
                ["card_image.error.loading_failed"] = "Image loading failed",
                ["collection.title"] = "Card Collection",
                ["collection.album_empty.title"] = "No cards collected yet",
                ["collection.album_empty.body"] = "Open a pack to add the first card to these albums, or browse the cards already available.",
                ["collection.album_empty.choose"] = "Choose a pack",
                ["collection.album_empty.browse"] = "Browse installed sets",
                ["collection.subtitle"] = "Browse installed sets, search your cards, and track new pulls",
                ["collection.action.all_sets"] = "All sets",
                ["collection.action.filters"] = "Filters and sorting",
                ["collection.filters.title"] = "Filter cards",
                ["collection.status.unavailable"] = "Collection unavailable: {0}",
                ["collection.status.no_content"] = "No card sets are installed yet. Open Content Library to choose what to download.",
                ["collection.set.metadata"] = "{0} · {1}/{2} collected · {3} new · {4}",
                ["collection.filter.empty"] = "No cards match these filters.",
            ["collection.filter.empty_preserved"] = "Your collection is unchanged.",
            ["collection.filter.clear_matches"] = "Clear filters",
                ["collection.filter.all_rarities"] = "All rarities",
                ["collection.filter.search"] = "Search name or number",
                ["collection.filter.rarity"] = "Rarity",
                ["collection.filter.owned_on"] = "Owned: ON",
                ["collection.filter.owned_off"] = "Owned: OFF",
                ["collection.filter.new_on"] = "New: ON",
                ["collection.filter.new_off"] = "New: OFF",
                ["collection.sort.label"] = "Sort",
                ["collection.sort.number"] = "Card number",
                ["collection.sort.name"] = "Name",
                ["collection.sort.rarity"] = "Rarity",
                ["collection.status.seen_save_failed"] = "Couldn't save the viewed-card status. The NEW badge was kept.",
                ["collection.summary.all"] = "{0} installed sets · {1}/{2} collected · {3} new",
                ["collection.summary.filtered"] = "{0} shown · {1}/{2} collected · {3} new",
                ["collection.owned"] = "Owned ×{0}",
                ["collection.unowned"] = "Not owned",
                ["gacha.status.unavailable"] = "Pack opening unavailable: {0}",
                ["gacha.pack.hint"] = "Tap to tear this simulated pack",
                ["gacha.pack.interaction.mobile"] = "Drag to rotate. Pull apart with two fingers to tear.",
                ["gacha.pack.interaction.desktop"] = "Drag to rotate. Pull outward from the center seam to tear.",
                ["gacha.pack.selection"] = "Pack {0} of {1} selected",
                ["gacha.status.open_failed"] = "Could not open this pack: {0}",
                ["gacha.badge.owned"] = "OWNED",
                ["gacha.reveal.progress"] = "Card {0} of {1}",
                ["gacha.action.view_results"] = "View results",
                ["gacha.action.reveal_next"] = "Reveal next",
                ["gacha.status.no_products"] = "No products are installed for this content language.",
                ["gacha.rule.verified"] = "VERIFIED RULES",
                ["gacha.rule.sourced_simulation"] = "SOURCED SIMULATION",
                ["gacha.rule.simulation"] = "SIMULATION",
                ["gacha.rule.simulation_notice"] = "Equal odds per installed printing. This is not historical pack collation.",
                ["gacha.rule.evidence.checked"] = "{0} · Confidence: {1} · checked {2}",
                ["gacha.rule.evidence.unverified"] = "Region and historical collation are unverified.",
                ["gacha.rule.confidence.unverified"] = "Unverified",
                ["gacha.rule.confidence.corroborated"] = "Corroborated",
                ["gacha.rule.confidence.authoritative"] = "Authoritative",
                ["gacha.action.rule_source_number"] = "Source {0}: {1}",
                ["gacha.reveal.ready"] = "Cards are ready",
                ["gacha.reveal.one_at_time"] = "Reveal them one at a time",
                ["gacha.reveal.pending_progress"] = "0 of {0} cards",
                ["gacha.action.reveal_first"] = "Reveal first card",
                ["gacha.action.reveal_all"] = "Reveal all",
                ["gacha.reveal.overview_title"] = "Cards from this pack",
                ["gacha.summary.title"] = "Pack complete",
                ["gacha.summary.metadata"] = "{0} cards · {1} new · Pack #{2}",
                ["gacha.title"] = "Open a Pack",
                ["gacha.detail.title"] = "Pack details",
                ["gacha.detail.examples"] = "Cards you could find",
                ["gacha.detail.rules"] = "About this pack",
                ["gacha.subtitle"] = "Choose installed content, inspect the rule, then reveal every card",
                ["gacha.action.prepare"] = "Prepare pack",
                ["gacha.action.open_one"] = "Open 1 pack",
                ["gacha.action.open_ten"] = "Open 10 packs",
                ["gacha.action.open_ten_again"] = "Open 10 again",
                ["gacha.confirm.title"] = "Confirm pack opening",
                ["gacha.confirm.body"] = "{0} × {1}\nCard language: {2}\nRule: {3}\nYour collection updates when you tear the pack.",
                ["gacha.action.confirm_open"] = "Open now",
                ["gacha.action.rule_source"] = "Rule source",
                ["gacha.action.tear"] = "Tear pack",
                ["gacha.action.all_products"] = "All products",
                ["gacha.action.open_another"] = "Open another",
                ["gacha.action.choose_another"] = "Choose another",
                ["gacha.odds.heading"] = "Average chance per card slot",
                ["gacha.odds.base_heading"] = "Odds use the weights for each slot. Duplicate limits and guarantees can change the final odds.",
                ["gacha.product.metadata"] = "{0} · {1} printings · {2}",
                ["gacha.reveal.metadata"] = "#{0} · {1} · {2} · Owned {3}",
                ["gacha.pack.batch_title"] = "{1} ×{0}",
                ["gacha.pack.batch_hint"] = "The first of {0} packs keeps the full ceremony; later cards use short transitions. Reveal all to skip.",
                ["gacha.reveal.batch_progress"] = "Pack {0}/{1} · Card {2}/{3}",
                ["gacha.summary.batch_title"] = "Batch complete",
                ["gacha.summary.batch_metadata"] = "{0} packs · {1} cards · {2} new · Pack #{3}",
                ["gacha.statistics.empty"] = "No opening history yet.",
                ["gacha.statistics.summary"] = "{0} packs · {1} cards\nLanguages: {2}\nSets: {3}\nRarities: {4}",
                ["gacha.history.empty"] = "Recent batches will appear here.",
                ["gacha.history.title"] = "Opening history",
                ["gacha.recovery.title"] = "Continue your opening",
                ["gacha.recovery.saved"] = "Your cards are saved",
                ["gacha.recovery.body"] = "Continue revealing or see all cards from this opening.",
                ["gacha.recovery.missing"] = "This opening is saved. Reinstall the card content to reveal its cards, or view the opening history.",
                ["gacha.recovery.progress"] = "Revealed {0}/{1}",
                ["gacha.recovery.continue"] = "Continue revealing",
                ["gacha.history.details"] = "Packs {1} · Cards {2} · New {3} · {4} · {0}",
                ["gacha.history.latest"] = "Most recent",
                ["gacha.history.older"] = "Earlier openings",
                ["gacha.opening.saved_badge"] = "Saved",
                ["gacha.history.view_cards"] = "View cards",
                ["gacha.history.no_card_details"] = "Individual card results are unavailable for this record.",
                ["gacha.history.content_missing"] = "Some saved cards are missing from your installed card content.",
                ["gacha.history.result_title"] = "Opening results",
                ["gacha.history.card_metadata"] = "#{0} · {1} · {2}",
                ["gacha.recovery.pack_count"] = "Packs opened · {0}",
                ["gacha.recovery.no_duplicate"] = "Resuming continues the reveal and keeps your saved cards and pack totals unchanged.",
                ["gacha.history.row"] = "{0} · {1} ×{2} · {3} cards · {4} new · {5}",
                ["main_menu.action.gacha"] = "Gacha",
                ["main_menu.action.collection"] = "Collection",
                ["main_menu.action.content"] = "Content",
                ["main_menu.action.settings"] = "Settings",
                ["home.top.title"] = "Trainer Home",
                ["home.top.subtitle"] = "Offline-first card archive",
                ["home.kicker"] = "TRAINER HUB",
                ["home.title"] = "Your card archive, one pack at a time",
                ["home.body"] = "Open simulated packs, review your collection, and install only the card languages you want.",
                ["home.section.destinations"] = "Choose your next stop",
                ["home.feature.gacha"] = "Choose an installed product and reveal every card.",
                ["home.feature.collection"] = "Browse owned cards, new pulls, and set completion.",
                ["home.feature.content"] = "Install, update, repair, or remove downloadable card data.",
                ["home.feature.settings"] = "Change language, feedback, save recovery, and account options.",
                ["home.nav.home"] = "Home",
                ["settings.title"] = "Settings",
                ["settings.hub.experience"] = "Game experience",
                ["settings.hub.content"] = "Content and data",
                ["settings.hub.support"] = "Support",
                ["settings.hub.feedback"] = "Sound and feedback",
                ["settings.hub.connected"] = "Connected",
                ["settings.hub.not_connected"] = "Not connected",
                ["settings.subtitle"] = "Languages, comfort, downloads, saves, and account safety",
                ["settings.value"] = "{0}: {1}",
                ["settings.language.title"] = "Language",
                ["settings.language.description"] = "Interface language changes menus only. Card language controls which card data you use.",
                ["settings.language.ui"] = "Interface language",
                ["settings.language.content"] = "Card content language",
                ["settings.language.status.ready"] = "Interface and card languages are saved independently.",
                ["settings.language.status.saved"] = "Language preference saved.",
                ["settings.language.status.failed"] = "The language preference could not be saved.",
                ["settings.language.fallback"] = "Requested {0}; using {1}.",
                ["language.en"] = "English",
                ["language.zh"] = "Simplified Chinese",
                ["language.ja"] = "Japanese",
                ["settings.experience.title"] = "Experience",
                ["settings.experience.description"] = "Choose the feedback and animation level that feels comfortable.",
                ["settings.experience.sound"] = "Sound cues",
                ["settings.experience.reduce_motion"] = "Reduce motion",
                ["settings.experience.haptics"] = "Haptics",
                ["settings.experience.animation_speed"] = "Animation speed",
                ["settings.experience.sound_on"] = "On",
                ["settings.experience.muted"] = "Muted",
                ["settings.experience.on"] = "On",
                ["settings.experience.off"] = "Off",
                ["settings.experience.auto_save"] = "Changes save automatically.",
                ["settings.experience.saved"] = "Saved automatically.",
                ["settings.experience.save_failed_safe"] = "The preference could not be saved. Nothing changed.",
                ["settings.download.title"] = "Downloads",
                ["settings.download.description"] = "Large downloads can wait for Wi-Fi. Every download still shows a confirmation first.",
                ["settings.download.status.ready"] = "This policy is shared with the Content Library.",
                ["settings.download.status.saved"] = "Download policy saved.",
                ["settings.download.status.failed"] = "The download policy could not be saved. Nothing changed.",
                ["content.policy.wifi_only"] = "Wi-Fi only for downloads of 100 MB or more",
                ["settings.recovery.title"] = "Save recovery",
                ["settings.recovery.description"] = "Export a verified backup or preview a file before importing.",
                ["settings.recovery.action.export"] = "Export backup",
                ["settings.recovery.action.preview"] = "Choose backup",
                ["settings.recovery.action.confirm"] = "Confirm import",
                ["settings.recovery.status.ready"] = "Ready. Downloaded card images are never included.",
                ["settings.recovery.status.exported"] = "Verified backup exported.",
                ["settings.recovery.status.cancelled"] = "File selection cancelled.",
                ["settings.recovery.status.error"] = "Recovery could not finish. Keep your backup file.",
                ["settings.recovery.status.preview_ready"] = "Preview verified. Confirm to replace current progress.",
                ["settings.recovery.status.imported"] = "Import complete. A safety backup was created first.",
                ["settings.recovery.status.unavailable"] = "Save recovery is unavailable.",
                ["settings.recovery.status.exported_safe"] = "Verified backup exported.",
                ["settings.recovery.page.preview"] = "Preview backup",
                ["settings.recovery.page.preview_heading"] = "Verified backup",
                ["settings.recovery.page.preview_body"] = "Review the saved collection. The next step asks whether to replace your local progress.",
                ["settings.recovery.page.exported"] = "Backup complete",
                ["settings.recovery.page.exported_heading"] = "Backup exported",
                ["settings.recovery.page.exported_body"] = "The file is at the location you chose. You can use it to restore your collection from Recovery tools.",
                ["settings.recovery.page.restored"] = "Restore complete",
                ["settings.recovery.page.restored_heading"] = "Collection restored",
                ["settings.recovery.page.restored_body"] = "The selected backup restored your collection. A safety copy of the previous save was kept.",
                ["settings.recovery.page.import_failed"] = "Import failed",
                ["settings.recovery.page.import_failed_heading"] = "Could not read the backup",
                ["settings.recovery.page.import_failed_body"] = "Keep the original file and choose a backup this game can read. Your collection is unchanged.",
                ["settings.recovery.action.export_current"] = "Export current collection first",
                ["settings.recovery.confirm.body_with_export"] = "Restoring replaces the collection on this device. You can export a separate copy first. Confirming still creates a safety backup.",
                ["settings.recovery.status.exported_current"] = "Current collection exported. The backup you selected for restore is still ready to review.",
                ["settings.recovery.page.preview_unchanged"] = "This preview leaves your current collection unchanged.",
                ["settings.recovery.page.restored_art_unavailable"] = "Card images for this collection are unavailable on this device.",
                ["settings.recovery.page.continue"] = "Continue to confirmation",
                ["settings.recovery.page.retry"] = "Choose another file",
                ["settings.recovery.page.return"] = "Back to recovery tools",
                ["settings.recovery.page.preview_date"] = "Created {0}",
                ["settings.recovery.page.preview_cards"] = "Distinct printings {0} · Total cards {1}",
                ["settings.recovery.page.preview_history"] = "Packs opened {0} · Opening records {1}",
                ["settings.recovery.page.preview_languages"] = "Interface {0} · Card content {1}",
                ["settings.recovery.status.error_safe"] = "Recovery could not finish. Keep your backup file.",
                ["settings.recovery.status.imported_safe"] = "Import complete. A safety backup was created first.",
                ["settings.recovery.confirm.title"] = "Replace current progress?",
                ["settings.recovery.confirm.body"] = "The selected backup is verified. A safety backup of current progress will be created before import.",
                ["settings.recovery.preview"] = "{0} · {1} printings / {2} cards · {3} packs · {4} batches · UI {5} / cards {6}",
                ["settings.recovery.action.cloud"] = "Cloud sync",
                ["settings.diagnostics.title"] = "Local data and diagnostics",
                ["settings.diagnostics.description"] = "Redacted diagnostics stay on this device. You decide when to export or clear them.",
                ["settings.diagnostics.summary"] = "{0} files · {1} used · kept up to {2} days / {3}. No automatic upload.",
                ["settings.diagnostics.save_protection.available"] = "Automatic local save is available.",
                ["settings.diagnostics.save_protection.active"] = "Save protection is active. Automatic overwrite stays off until recovery succeeds.",
                ["settings.diagnostics.action.export"] = "Export diagnostics",
                ["settings.diagnostics.action.clear"] = "Clear diagnostics",
                ["settings.diagnostics.status.ready"] = "Only controlled, redacted diagnostic logs are included.",
                ["settings.diagnostics.status.exported_safe"] = "Redacted diagnostics exported.",
                ["settings.diagnostics.result.title"] = "Export complete",
                ["settings.cloud.failure.title"] = "Sync incomplete",
                ["settings.cloud.failure.heading"] = "Try again",
                ["settings.cloud.failure.body"] = "The sync did not finish.",
                ["settings.cloud.failure.local_preserved"] = "Your local collection is still available. You can return to the game and review the conflict later.",
                ["settings.cloud.failure.unverified"] = "The local save could not be verified. Check your saves before trying again.",
                ["settings.cloud.failure.pending"] = "Sync conflict still pending",
                ["settings.cloud.failure.retry"] = "Retry",
                ["settings.cloud.result.title"] = "Sync complete",
                ["settings.cloud.result.heading"] = "Collection synced",
                ["settings.cloud.result.body"] = "Your selected save is ready. You can keep collecting.",
                ["settings.cloud.result.done"] = "Done",
                ["settings.identity.connected.heading"] = "Your collection goes with you",
                ["settings.identity.connected.return"] = "Return to game",
                ["settings.diagnostics.result.heading"] = "Diagnostics exported",
                ["settings.diagnostics.result.body"] = "Saved to the location you chose. This file helps troubleshoot issues and cannot restore your collection.",
                ["settings.diagnostics.result.done"] = "Done",
                ["settings.diagnostics.status.cleared"] = "Local diagnostic logs cleared.",
                ["settings.diagnostics.status.cancelled"] = "Diagnostic export cancelled.",
                ["settings.diagnostics.status.error_safe"] = "Diagnostics could not continue. Your saves and settings were not changed.",
                ["settings.diagnostics.confirm.title"] = "Clear local diagnostics?",
                ["settings.diagnostics.confirm.body"] = "This permanently deletes controlled diagnostic logs on this device. Cards, saves, settings, and downloaded content are not changed.",
                ["settings.account.title"] = "Account and cloud",
                ["settings.account.description"] = "A recoverable PLAYER ID is separate from anonymous cloud service availability.",
                ["settings.cloud.title"] = "Cloud save conflict",
                ["settings.cloud.description"] = "Review both saves before choosing. Downloaded card images are not affected.",
                ["settings.cloud.status.none"] = "No unresolved cloud conflict.",
                ["settings.cloud.local"] = "Local progress",
                ["settings.cloud.remote"] = "Cloud progress",
                ["settings.cloud.summary"] = "{0}\nPrintings: {1} · Cards: {2} · Packs: {3} · Batches: {4}",
                ["settings.cloud.action.local"] = "Keep local",
                ["settings.cloud.action.remote"] = "Use cloud",
                ["settings.cloud.action.merge"] = "Safe merge",
                ["settings.cloud.action.close"] = "Close",
                ["settings.cloud.merge_notice"] = "Safe merge keeps the highest count for each card and unites distinct recent batches; it never adds duplicate snapshot counts.",
                ["settings.cloud.status.resolving"] = "Saving your choice…",
                ["settings.cloud.status.resolved"] = "Conflict resolved. A safety backup was created first.",
                ["settings.cloud.status.failed"] = "Nothing changed. Review both saves and try again.",
                ["settings.cloud.status.backup_failed"] = "A safety backup could not be created, so nothing changed.",
                ["settings.cloud.status.resolved_safe"] = "Conflict resolved. A safety backup was created first.",
                ["settings.cloud.status.failed_safe"] = "Nothing changed. Review both saves and try again.",
                ["settings.cloud.status.backup_failed_safe"] = "A safety backup could not be created, so nothing changed.",
                ["settings.cloud.confirm.title"] = "Confirm save choice",
                ["settings.cloud.confirm.body"] = "This choice updates local and cloud progress only after a safety backup succeeds.",
                ["settings.identity.status.setup_required"] = "Recoverable PLAYER ID needs external Unity Player Accounts setup. Progress remains on this device.",
                ["settings.identity.status.available"] = "Add a recoverable PLAYER ID to this progress.",
                ["settings.identity.status.connected"] = "Recoverable PLAYER ID: {0}",
                ["settings.identity.action.connect"] = "Set PLAYER ID",
                ["settings.identity.status.connecting"] = "Opening secure sign-in…",
                ["settings.identity.status.linked"] = "Recoverable PLAYER ID is ready.",
                ["settings.identity.status.cloud_pending"] = "PLAYER ID is ready, but initial cloud sync is still pending. Your local progress remains available.",
                ["settings.identity.status.conflict"] = "PLAYER ID is ready. Choose which progress to keep.",
                ["settings.identity.status.failed"] = "PLAYER ID was not changed. Your local progress remains available.",
                ["settings.identity.status.cloud_pending_safe"] = "PLAYER ID is ready, but initial cloud sync is still pending. Your local progress remains available.",
                ["settings.identity.status.failed_safe"] = "PLAYER ID was not changed. Your local progress remains available."
            };

        private static readonly Dictionary<string, string> LocalizedCache =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, TableLoad> Tables = new Dictionary<string, TableLoad>(StringComparer.Ordinal);
        private static LocalizationSettings settings;
        private static LocalizedStringDatabase database;
        private static SynchronizationContext uiContext;
        private static AsyncOperationHandle<Locale> pendingLocale;
        private static Action<AsyncOperationHandle<Locale>> localeCompleted;
        private static string currentLocaleId;
        private static int generation;
        private static bool notificationQueued;

        private sealed class TableLoad
        {
            public AsyncOperationHandle<StringTable> Handle;
            public Action<AsyncOperationHandle<StringTable>> Completed;
        }

        /// <summary>The current locale's text is ready or was refreshed. Read labels again without changing page state.</summary>
        public static event Action TextChanged;

        public static string Get(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return string.Empty;

            string fallback = EnglishFallbacks.TryGetValue(key, out string value) ? value : key;
            if (!LocalizationSettings.HasSettings)
                return fallback;

            try
            {
                EnsureSource();
                var localeOperation = settings.GetSelectedLocaleAsync();
                if (!localeOperation.IsValid())
                    return fallback;
                if (!localeOperation.IsDone)
                {
                    ObserveLocale(localeOperation);
                    return fallback;
                }
                if (localeOperation.Status != AsyncOperationStatus.Succeeded || localeOperation.Result == null)
                    return fallback;
                Locale locale = localeOperation.Result;
                string localeId = locale.Identifier.Code;
                if (currentLocaleId != localeId)
                {
                    ClearLoads();
                    currentLocaleId = localeId;
                }
                TableLoad table = GetTable(locale);
                if (!table.Handle.IsValid() || !table.Handle.IsDone ||
                    table.Handle.Status != AsyncOperationStatus.Succeeded || table.Handle.Result == null)
                    return fallback;
                string cacheKey = localeId + "\n" + key;
                if (LocalizedCache.TryGetValue(cacheKey, out string localized))
                    return localized;

                // This overload formats an already-loaded entry. Unlike the database's synchronous
                // GetLocalizedString, it never calls WaitForCompletion or loads another table.
                StringTableEntry entry = table.Handle.Result.GetEntry(key);
                localized = entry?.GetLocalizedString(locale, null, locale as PseudoLocale);
                if (string.IsNullOrWhiteSpace(localized))
                    return fallback;

                LocalizedCache[cacheKey] = localized;
                return localized;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        public static string Format(string key, params object[] arguments)
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), arguments ?? Array.Empty<object>());
        }

        public static string LanguageName(string languageId)
        {
            if (string.IsNullOrWhiteSpace(languageId))
                return "—";
            string id = languageId.Trim();
            int separator = id.IndexOfAny(new[] { '-', '_' });
            string language = (separator < 0 ? id : id.Substring(0, separator)).ToLowerInvariant();
            return language switch
            {
                "en" => Get("language.en"),
                "zh" => Get("language.zh"),
                "ja" => Get("language.ja"),
                _ => "—"
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeState()
        {
            if (settings != null)
                settings.OnSelectedLocaleChanged -= OnLocaleChanged;
            ClearLoads();
            settings = null;
            database = null;
            uiContext = null;
            TextChanged = null;
        }

        private static void EnsureSource()
        {
            var nextSettings = LocalizationSettings.Instance;
            var nextDatabase = nextSettings.GetStringDatabase();
            uiContext = SynchronizationContext.Current ?? uiContext;
            if (ReferenceEquals(settings, nextSettings) && ReferenceEquals(database, nextDatabase))
                return;
            if (settings != null)
                settings.OnSelectedLocaleChanged -= OnLocaleChanged;
            ClearLoads();
            settings = nextSettings;
            database = nextDatabase;
            settings.OnSelectedLocaleChanged += OnLocaleChanged;
        }

        private static void ObserveLocale(AsyncOperationHandle<Locale> operation)
        {
            if (pendingLocale.IsValid() && pendingLocale.Equals(operation))
                return;
            if (pendingLocale.IsValid() && localeCompleted != null)
                pendingLocale.Completed -= localeCompleted;
            int observedGeneration = generation;
            pendingLocale = operation;
            localeCompleted = completed =>
            {
                if (observedGeneration != generation || completed.Status != AsyncOperationStatus.Succeeded || completed.Result == null)
                    return;
                currentLocaleId = completed.Result.Identifier.Code;
                TableLoad table = GetTable(completed.Result);
                if (table.Handle.IsValid() && table.Handle.IsDone && table.Handle.Status == AsyncOperationStatus.Succeeded)
                    QueueTextChanged(observedGeneration, currentLocaleId);
            };
            operation.Completed += localeCompleted;
        }

        private static TableLoad GetTable(Locale locale)
        {
            string localeId = locale.Identifier.Code;
            if (Tables.TryGetValue(localeId, out TableLoad existing) && existing.Handle.IsValid())
                return existing;
            if (existing != null)
                LocalizedCache.Clear();
            // Locale and table handles belong to LocalizationSettings/StringDatabase. We borrow
            // them and remove only our callbacks; releasing them here would break other consumers.
            var load = new TableLoad { Handle = database.GetTableAsync(TableName, locale) };
            Tables[localeId] = load;
            if (load.Handle.IsValid() && !load.Handle.IsDone)
            {
                int observedGeneration = generation;
                load.Completed = completed =>
                {
                    if (observedGeneration == generation && completed.Status == AsyncOperationStatus.Succeeded && completed.Result != null)
                        QueueTextChanged(observedGeneration, localeId);
                };
                load.Handle.Completed += load.Completed;
            }
            return load;
        }

        private static void OnLocaleChanged(Locale locale)
        {
            ClearLoads();
            if (locale == null || database == null)
                return;
            currentLocaleId = locale.Identifier.Code;
            TableLoad table = GetTable(locale);
            if (table.Handle.IsValid() && table.Handle.IsDone && table.Handle.Status == AsyncOperationStatus.Succeeded)
                QueueTextChanged(generation, currentLocaleId);
        }

        private static void QueueTextChanged(int observedGeneration, string localeId)
        {
            if (notificationQueued || observedGeneration != generation)
                return;
            notificationQueued = true;
            void Notify(object _)
            {
                if (observedGeneration != generation)
                    return;
                notificationQueued = false;
                if (settings == null || !ReferenceEquals(LocalizationSettings.Instance, settings))
                    return;
                var selected = settings.GetSelectedLocaleAsync();
                if (selected.IsValid() && selected.IsDone && selected.Status == AsyncOperationStatus.Succeeded &&
                    selected.Result != null && selected.Result.Identifier.Code == localeId)
                    TextChanged?.Invoke();
            }
            if (uiContext != null)
                uiContext.Post(Notify, null);
            else
                Notify(null);
        }

        private static void ClearLoads()
        {
            generation++;
            notificationQueued = false;
            if (pendingLocale.IsValid() && localeCompleted != null)
                pendingLocale.Completed -= localeCompleted;
            pendingLocale = default;
            localeCompleted = null;
            foreach (TableLoad table in Tables.Values)
                if (table.Handle.IsValid() && table.Completed != null)
                    table.Handle.Completed -= table.Completed;
            Tables.Clear();
            LocalizedCache.Clear();
            currentLocaleId = null;
        }
    }
}
