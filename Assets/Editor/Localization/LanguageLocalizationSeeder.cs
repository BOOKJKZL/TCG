using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Platform.Android;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

public static class LanguageLocalizationSeeder
{
    private const string CollectionName = "Card_UI";
    private const string AppDisplayNameKey = "app.display_name";
    private const string SettingsAssetPath = "Assets/Resources/Data/Localization/Localization Settings.asset";
    private const string JapaneseLocaleAssetPath =
        "Assets/Resources/Data/Localization/Japanese (ja).asset";
    private const string JapaneseTableAssetPath =
        "Assets/Resources/Data/Localization/Card_UI_ja.asset";

    [MenuItem("Tools/Universal Gacha/Seed Language Configuration")]
    public static void Seed()
    {
        EnsureLocalizationSettings();

        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(CollectionName);
        if (collection == null)
            throw new InvalidOperationException($"Localization collection '{CollectionName}' was not found.");

        StringTable english = collection.GetTable("en") as StringTable;
        StringTable chinese = collection.GetTable("zh") as StringTable;
        if (english == null || chinese == null)
            throw new InvalidOperationException("English and Simplified Chinese string tables are required.");

        Locale japaneseLocale = EnsureJapaneseLocale();
        StringTable japanese = collection.GetTable("ja") as StringTable ??
                               collection.AddNewTable(
                                   japaneseLocale.Identifier,
                                   JapaneseTableAssetPath) as StringTable;
        if (japanese == null)
            throw new InvalidOperationException("The Japanese string table could not be created.");

        Apply(english, new Dictionary<string, string>
        {
            [AppDisplayNameKey] = "Universal Gacha Simulator",
            ["common.action.back"] = "Back",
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
            ["settings.language.title"] = "Language",
            ["settings.language.ui"] = "Interface language",
            ["settings.language.content"] = "Card content language",
            ["settings.language.fallback"] = "Requested {0}; using {1}.",
            ["settings.language.only_installed"] = "Only one card language is installed.",
            ["language.en"] = "English",
            ["language.zh"] = "Simplified Chinese",
            ["language.ja"] = "Japanese",
            ["content.title"] = "Content Library",
            ["content.subtitle"] = "Install, update, repair, or remove content packs without losing collection progress",
            ["content.action.back"] = "Main menu",
            ["content.action.refresh"] = "Refresh catalog",
            ["content.action.install"] = "Install",
            ["content.action.update"] = "Update",
            ["content.action.repair"] = "Repair",
            ["content.action.resume"] = "Resume",
            ["content.action.retry"] = "Retry",
            ["content.action.pause"] = "Pause",
            ["content.action.cancel"] = "Cancel",
            ["content.action.download"] = "Download",
            ["content.action.remove"] = "Remove",
            ["content.action.confirm_remove"] = "Confirm remove",
            ["content.catalog.loading"] = "Checking available content...",
            ["content.catalog.loaded"] = "{0} content packs available.",
            ["content.catalog.loaded_one"] = "{0} content pack available.",
            ["content.filter.show"] = "Filters",
            ["content.filter.hide"] = "Hide filters",
            ["content.catalog.empty"] = "No downloadable content is listed in this catalog.",
            ["content.catalog.unavailable"] = "The content catalog is unavailable: {0}",
            ["content.catalog.not_configured"] = "Remote content is not configured yet.",
            ["content.catalog.cached"] = "Offline · showing {0} packs from the last verified catalog.",
            ["content.catalog.cached_one"] = "Offline · showing {0} pack from the last verified catalog.",
            ["content.catalog.cache_warning"] = "{0} packs available, but the offline catalog cache could not be updated.",
            ["content.catalog.cache_warning_one"] = "{0} pack available, but the offline catalog cache could not be updated.",
            ["content.queue.restore_warning"] = "The saved download queue may have changed. Review your selected packs.",
            ["content.package.metadata"] = "Version {0} · {1}",
            ["content.status.ready"] = "Ready to install",
            ["content.status.checking"] = "Checking storage and installed version...",
            ["content.status.blocked"] = "Cannot start",
            ["content.status.insufficient_space"] = "Not enough storage",
            ["content.status.invalid_package"] = "Package metadata is invalid",
            ["content.status.storage_unavailable"] = "Storage is unavailable",
            ["content.status.downloading"] = "Downloading",
            ["content.status.paused"] = "Download paused",
            ["content.status.installing"] = "Verifying and installing...",
            ["content.status.installed"] = "Installed",
            ["content.status.current"] = "Already up to date",
            ["content.status.cancelled"] = "Cancelled",
            ["content.status.failed"] = "Operation failed",
            ["content.status.warning"] = "Installed with cleanup warning: {0}",
            ["content.status.update_available"] = "Update available",
            ["content.status.remove_confirm"] = "Remove downloaded cards? Collection progress stays saved.",
            ["content.status.removing"] = "Removing downloaded content...",
            ["content.status.removed"] = "Content removed. Collection progress is still saved.",
            ["content.status.remove_failed"] = "Content removal failed: {0}",
            ["content.status.remove_warning"] = "Content removed with cleanup warning: {0}",
            ["content.progress"] = "{0}% · {1} / {2}",
            ["content.recommended.title"] = "Recommended first pack selected",
            ["content.recommended.body"] = "{0} is ready for review. Check storage and network details, then confirm the download.",
            ["content.action.choose_another"] = "Choose another",
            ["content.confirm.download.title"] = "Confirm content download",
            ["content.confirm.download.field.pack"] = "Content packs",
            ["content.confirm.download.selected"] = "Selected series",
            ["content.confirm.download.field.dependencies"] = "Required packs",
            ["content.confirm.download.field.size"] = "Download size",
            ["content.confirm.download.field.installed"] = "Size after installation",
            ["content.confirm.download.field.available"] = "Available space",
            ["content.confirm.download.field.required"] = "Required space",
            ["content.confirm.download.field.network"] = "Current network",
            ["content.confirm.download.body"] = "{0} selected · {1} required packages\nDownload {2} · Install {3}\n{4}",
            ["content.confirm.download.package_body"] = "{0}\n{1} required packages · Download {2} · Install {3}\n{4}",
            ["content.confirm.remove.title"] = "Remove downloaded content?",
            ["content.confirm.remove.body"] = "Remove {0} from this device? Your collection progress stays saved.",
            ["content.action.confirm_download"] = "Download",
            ["content.action.cancel_confirmation"] = "Cancel",
            ["content.status.queued"] = "Queued for download",
            ["common.action.retry"] = "Retry",
            ["common.action.manage_content"] = "Manage content",
            ["common.status.loading"] = "Loading…",
            ["common.action.main_menu"] = "Main menu",
            ["common.action.close"] = "Close",
            ["common.action.cancel"] = "Cancel",
            ["player_error.not_installed.title"] = "Content not installed",
            ["player_error.not_installed.body"] = "Choose a content pack to continue.",
            ["player_error.offline.title"] = "You're offline",
            ["player_error.offline.body"] = "Connect and retry, or continue with downloaded content.",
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
            ["collection.status.no_content"] = "No card sets are installed yet. Open Content Library to choose what to download.",
            ["content.filter.empty"] = "No content packs match the current filters.",
            ["common.action.clear"] = "Clear",
            ["common.badge.new"] = "NEW",
            ["card_image.error.invalid_path"] = "Invalid image path",
            ["card_image.error.not_installed"] = "Image not installed",
            ["card_image.error.verification_failed"] = "Image verification failed",
            ["card_image.error.loading_failed"] = "Image loading failed",
            ["collection.title"] = "Card Collection",
            ["collection.subtitle"] = "Browse installed sets, search your cards, and track new pulls",
            ["collection.action.all_sets"] = "All sets",
            ["collection.action.filters"] = "Filters and sorting",
            ["collection.filters.title"] = "Filter cards",
            ["collection.status.unavailable"] = "Collection unavailable: {0}",
            ["collection.set.metadata"] = "{0} · {1}/{2} collected · {3} new · {4}",
            ["collection.filter.empty"] = "No cards match these filters.",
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
            ["gacha.summary.title"] = "Pack complete",
            ["gacha.summary.metadata"] = "{0} cards · {1} new · Pack #{2}",
            ["gacha.title"] = "Open a Pack",
            ["gacha.subtitle"] = "Choose installed content, inspect the rule, then reveal every card",
            ["gacha.action.prepare"] = "Prepare pack",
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
            ["main_menu.action.gacha"] = "Gacha",
            ["main_menu.action.collection"] = "Collection",
            ["main_menu.action.content"] = "Content",
            ["main_menu.action.settings"] = "Settings",
            ["home.top.title"] = "Trainer Home",
            ["home.top.subtitle"] = "Offline-first card archive",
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
            ["settings.language.description"] = "Interface language changes menus only. Card language controls which card data you use.",
            ["settings.language.status.ready"] = "Interface and card languages are saved independently.",
            ["settings.language.status.saved"] = "Language preference saved.",
            ["settings.language.status.failed"] = "The language preference could not be saved.",
            ["settings.experience.description"] = "Choose the feedback and animation level that feels comfortable.",
            ["settings.experience.save_failed"] = "The preference could not be saved. Nothing changed.",
            ["settings.experience.save_failed_safe"] = "The preference could not be saved. Nothing changed.",
            ["settings.download.title"] = "Downloads",
            ["settings.download.description"] = "Large downloads can wait for Wi-Fi. Every download still shows a confirmation first.",
            ["settings.download.status.ready"] = "This policy is shared with the Content Library.",
            ["settings.download.status.saved"] = "Download policy saved.",
            ["settings.download.status.failed"] = "The download policy could not be saved. Nothing changed.",
            ["settings.diagnostics.title"] = "Local data and diagnostics",
            ["settings.diagnostics.description"] = "Redacted diagnostics stay on this device. You decide when to export or clear them.",
            ["settings.diagnostics.summary"] = "{0} files · {1} used · kept up to {2} days / {3}. No automatic upload.",
            ["settings.diagnostics.save_protection.available"] = "Automatic local save is available.",
            ["settings.diagnostics.save_protection.active"] = "Save protection is active. Automatic overwrite stays off until recovery succeeds.",
            ["settings.diagnostics.action.export"] = "Export diagnostics",
            ["settings.diagnostics.action.clear"] = "Clear diagnostics",
            ["settings.diagnostics.status.ready"] = "Only controlled, redacted diagnostic logs are included.",
            ["settings.diagnostics.status.exported_safe"] = "Redacted diagnostics exported.",
            ["settings.diagnostics.status.cleared"] = "Local diagnostic logs cleared.",
            ["settings.diagnostics.status.cancelled"] = "Diagnostic export cancelled.",
            ["settings.diagnostics.status.error_safe"] = "Diagnostics could not continue. Your saves and settings were not changed.",
            ["settings.diagnostics.confirm.title"] = "Clear local diagnostics?",
            ["settings.diagnostics.confirm.body"] = "This permanently deletes controlled diagnostic logs on this device. Cards, saves, settings, and downloaded content are not changed.",
            ["settings.recovery.status.exported_safe"] = "Verified backup exported.",
            ["settings.recovery.status.exported"] = "Verified backup exported.",
            ["settings.recovery.status.error"] = "Recovery could not finish. Keep your backup file.",
            ["settings.recovery.status.imported"] = "Import complete. A safety backup was created first.",
            ["settings.recovery.status.error_safe"] = "Recovery could not finish. Keep your backup file.",
            ["settings.recovery.status.imported_safe"] = "Import complete. A safety backup was created first.",
            ["settings.recovery.confirm.title"] = "Replace current progress?",
            ["settings.recovery.confirm.body"] = "The selected backup is verified. A safety backup of current progress will be created before import.",
            ["settings.account.title"] = "Account and cloud",
            ["settings.account.description"] = "A recoverable PLAYER ID is separate from anonymous cloud service availability.",
            ["settings.cloud.status.resolved_safe"] = "Conflict resolved. A safety backup was created first.",
            ["settings.cloud.status.resolved"] = "Conflict resolved. A safety backup was created first.",
            ["settings.cloud.status.failed"] = "Nothing changed. Review both saves and try again.",
            ["settings.cloud.status.backup_failed"] = "A safety backup could not be created, so nothing changed.",
            ["settings.cloud.status.failed_safe"] = "Nothing changed. Review both saves and try again.",
            ["settings.cloud.status.backup_failed_safe"] = "A safety backup could not be created, so nothing changed.",
            ["settings.cloud.confirm.title"] = "Confirm save choice",
            ["settings.cloud.confirm.body"] = "This choice updates local and cloud progress only after a safety backup succeeds.",
            ["settings.identity.status.cloud_pending_safe"] = "PLAYER ID is ready, but initial cloud sync is still pending. Your local progress remains available.",
            ["settings.identity.status.cloud_pending"] = "PLAYER ID is ready, but initial cloud sync is still pending. Your local progress remains available.",
            ["settings.identity.status.failed"] = "PLAYER ID was not changed. Your local progress remains available.",
            ["settings.identity.status.failed_safe"] = "PLAYER ID was not changed. Your local progress remains available."
        });

        Apply(chinese, new Dictionary<string, string>
        {
            [AppDisplayNameKey] = "万能抽卡模拟器",
            ["common.action.back"] = "返回",
            ["start.title"] = "万用抽卡模拟器",
            ["start.body"] = "打开模拟卡包，按自己的节奏建立卡牌收藏。",
            ["start.action.start"] = "开始",
            ["start.action.loading"] = "正在进入首页…",
            ["common.navigation.loading"] = "正在打开页面…",
            ["common.navigation.failed"] = "无法打开页面，请重试。",
            ["common.language.loading"] = "正在切换语言…",
            ["home.exit.title"] = "退出游戏？",
            ["home.exit.body"] = "已保存的收藏会保留，下次可继续。",
            ["home.exit.confirm"] = "退出",
            ["card.variant.unknown"] = "其他版本",
            ["settings.language.title"] = "语言设置",
            ["settings.language.ui"] = "界面语言",
            ["settings.language.content"] = "卡牌内容语言",
            ["settings.language.fallback"] = "未安装 {0} 内容，当前使用 {1}。",
            ["settings.language.only_installed"] = "目前只安装了一种卡牌内容语言。",
            ["language.en"] = "英语",
            ["language.zh"] = "简体中文",
            ["language.ja"] = "日语",
            ["content.title"] = "内容库",
            ["content.subtitle"] = "安装、更新、修复或删除内容包，不会丢失收藏进度",
            ["content.action.back"] = "主菜单",
            ["content.action.refresh"] = "刷新目录",
            ["content.action.install"] = "安装",
            ["content.action.update"] = "更新",
            ["content.action.repair"] = "修复",
            ["content.action.resume"] = "继续",
            ["content.action.retry"] = "重试",
            ["content.action.pause"] = "暂停",
            ["content.action.cancel"] = "取消",
            ["content.action.download"] = "下载",
            ["content.action.remove"] = "删除内容",
            ["content.action.confirm_remove"] = "确认删除",
            ["content.catalog.loading"] = "正在检查可用内容……",
            ["content.catalog.loaded"] = "可下载 {0} 个内容包。",
            ["content.catalog.loaded_one"] = "可下载 {0} 个内容包。",
            ["content.filter.show"] = "筛选",
            ["content.filter.hide"] = "收起筛选",
            ["content.catalog.empty"] = "此目录没有可下载内容。",
            ["content.catalog.unavailable"] = "内容目录暂不可用：{0}",
            ["content.catalog.not_configured"] = "尚未配置远程内容。",
            ["content.catalog.cached"] = "离线模式 · 正在显示上次验证通过的目录中的 {0} 个内容包。",
            ["content.catalog.cached_one"] = "离线模式 · 正在显示上次验证通过的目录中的 {0} 个内容包。",
            ["content.catalog.cache_warning"] = "可用内容包：{0}，但无法更新离线目录缓存。",
            ["content.catalog.cache_warning_one"] = "可用内容包：{0}，但无法更新离线目录缓存。",
            ["content.queue.restore_warning"] = "已保存的下载队列可能有变动。请检查所选卡包。",
            ["content.package.metadata"] = "版本 {0} · {1}",
            ["content.status.ready"] = "可以安装",
            ["content.status.checking"] = "正在检查储存空间与已安装版本……",
            ["content.status.blocked"] = "暂时无法开始",
            ["content.status.insufficient_space"] = "储存空间不足",
            ["content.status.invalid_package"] = "内容包资料无效",
            ["content.status.storage_unavailable"] = "无法读取储存空间",
            ["content.status.downloading"] = "下载中",
            ["content.status.paused"] = "下载已暂停",
            ["content.status.installing"] = "正在验证并安装……",
            ["content.status.installed"] = "已安装",
            ["content.status.current"] = "已是最新版本",
            ["content.status.cancelled"] = "已取消",
            ["content.status.failed"] = "操作失败",
            ["content.status.warning"] = "已安装，但清理下载文件失败：{0}",
            ["content.status.update_available"] = "有可用更新",
            ["content.status.remove_confirm"] = "删除已下载卡牌？收藏进度会继续保留。",
            ["content.status.removing"] = "正在删除已下载内容……",
            ["content.status.removed"] = "内容已删除，收藏进度仍然保留。",
            ["content.status.remove_failed"] = "内容删除失败：{0}",
            ["content.status.remove_warning"] = "内容已删除，但清理有警告：{0}",
            ["content.progress"] = "{0}% · {1} / {2}",
            ["content.recommended.title"] = "已选择首个内容包",
            ["content.recommended.body"] = "已选中 {0}。请检查存储空间、网络状态，然后确认下载。",
            ["content.action.choose_another"] = "选择其他内容",
            ["content.confirm.download.title"] = "确认下载内容",
            ["content.confirm.download.field.pack"] = "内容包",
            ["content.confirm.download.selected"] = "已选系列",
            ["content.confirm.download.field.dependencies"] = "依赖内容包",
            ["content.confirm.download.field.size"] = "下载大小",
            ["content.confirm.download.field.installed"] = "安装后占用",
            ["content.confirm.download.field.available"] = "可用空间",
            ["content.confirm.download.field.required"] = "所需空间",
            ["content.confirm.download.field.network"] = "当前网络",
            ["content.confirm.download.body"] = "已选 {0} 个 · 需要 {1} 个内容包\n下载 {2} · 安装后 {3}\n{4}",
            ["content.confirm.download.package_body"] = "{0}\n需要 {1} 个内容包 · 下载 {2} · 安装后 {3}\n{4}",
            ["content.confirm.remove.title"] = "删除已下载内容？",
            ["content.confirm.remove.body"] = "删除此设备上的 {0}？收藏进度仍会保留。",
            ["content.action.confirm_download"] = "下载",
            ["content.action.cancel_confirmation"] = "取消",
            ["content.status.queued"] = "已加入下载队列",
            ["common.action.retry"] = "重试",
            ["common.action.manage_content"] = "管理内容",
            ["common.status.loading"] = "加载中……",
            ["common.action.main_menu"] = "主菜单",
            ["common.action.close"] = "关闭",
            ["common.action.cancel"] = "取消",
            ["player_error.not_installed.title"] = "内容尚未安装",
            ["player_error.not_installed.body"] = "请进入内容库选择下载内容。",
            ["player_error.offline.title"] = "当前离线",
            ["player_error.offline.body"] = "请连接网络后重试，或使用已下载内容。",
            ["player_error.catalog_corrupt.title"] = "内容目录无法使用",
            ["player_error.catalog_corrupt.body"] = "请重试；请管理已下载内容。",
            ["player_error.verification_failed.title"] = "内容验证失败",
            ["player_error.verification_failed.body"] = "此内容未安装。请重新下载。",
            ["player_error.insufficient_space.title"] = "存储空间不足",
            ["player_error.insufficient_space.body"] = "请删除已下载内容后重试。",
            ["player_error.service_unavailable.title"] = "当前无法使用",
            ["player_error.service_unavailable.body"] = "请重试。",
            ["player_error.unexpected.title"] = "暂时无法继续",
            ["player_error.unexpected.body"] = "请重试或返回主菜单。",
            ["collection.status.no_content"] = "尚未安装卡牌系列。请打开内容库选择要下载的内容。",
            ["content.filter.empty"] = "没有符合当前筛选条件的内容包。",
            ["common.action.clear"] = "清除筛选",
            ["common.badge.new"] = "新卡",
            ["card_image.error.invalid_path"] = "图片路径无效",
            ["card_image.error.not_installed"] = "卡图尚未安装",
            ["card_image.error.verification_failed"] = "卡图校验失败",
            ["card_image.error.loading_failed"] = "卡图加载失败",
            ["collection.title"] = "卡牌收藏",
            ["collection.subtitle"] = "浏览已安装系列、搜索收藏并查看新获得卡牌",
            ["collection.action.all_sets"] = "全部系列",
            ["collection.action.filters"] = "筛选与排序",
            ["collection.filters.title"] = "筛选卡牌",
            ["collection.status.unavailable"] = "收藏浏览暂不可用：{0}",
            ["collection.set.metadata"] = "{0} 年 · 已收藏 {1}/{2} · {3} 张新卡 · {4}",
            ["collection.filter.empty"] = "没有符合当前筛选条件的卡牌。",
            ["collection.filter.all_rarities"] = "全部稀有度",
            ["collection.filter.search"] = "搜索名称或卡号",
            ["collection.filter.rarity"] = "稀有度",
            ["collection.filter.owned_on"] = "仅拥有：开",
            ["collection.filter.owned_off"] = "仅拥有：关",
            ["collection.filter.new_on"] = "仅新卡：开",
            ["collection.filter.new_off"] = "仅新卡：关",
            ["collection.sort.label"] = "排序",
            ["collection.sort.number"] = "卡牌编号",
            ["collection.sort.name"] = "名称",
            ["collection.sort.rarity"] = "稀有度",
            ["collection.status.seen_save_failed"] = "无法保存已查看状态，NEW 标记已保留。",
            ["collection.summary.all"] = "已安装 {0} 个系列 · 已收藏 {1}/{2} · {3} 张新卡",
            ["collection.summary.filtered"] = "显示 {0} 张 · 已收藏 {1}/{2} · {3} 张新卡",
            ["collection.owned"] = "已拥有 ×{0}",
            ["collection.unowned"] = "尚未拥有",
            ["gacha.status.unavailable"] = "开包功能暂不可用：{0}",
            ["gacha.pack.hint"] = "点击撕开这个模拟卡包",
            ["gacha.pack.interaction.mobile"] = "移动卡包查看前面、后面；用2指分开卡包。",
            ["gacha.pack.interaction.desktop"] = "移动卡包查看前面、后面；在中间分开卡包。",
            ["gacha.pack.selection"] = "已选择第 {0} / {1} 包",
            ["gacha.status.open_failed"] = "无法开启这个卡包：{0}",
            ["gacha.badge.owned"] = "已拥有",
            ["gacha.reveal.progress"] = "第 {0} / {1} 张",
            ["gacha.action.view_results"] = "查看结果",
            ["gacha.action.reveal_next"] = "翻开下一张",
            ["gacha.status.no_products"] = "当前内容语言没有已安装卡包。",
            ["gacha.rule.verified"] = "已验证规则",
            ["gacha.rule.sourced_simulation"] = "来源模拟规则",
            ["gacha.rule.simulation"] = "模拟规则",
            ["gacha.rule.simulation_notice"] = "每个已安装印刷版本等概率；这不代表历史真实卡包配列。",
            ["gacha.rule.evidence.checked"] = "{0} · 可信度：{1} · 核验于 {2}",
            ["gacha.rule.evidence.unverified"] = "地区与历史配列均未核验。",
            ["gacha.rule.confidence.unverified"] = "未核验",
            ["gacha.rule.confidence.corroborated"] = "已佐证",
            ["gacha.rule.confidence.authoritative"] = "权威来源",
            ["gacha.action.rule_source_number"] = "来源 {0}：{1}",
            ["gacha.reveal.ready"] = "卡牌已经准备好",
            ["gacha.reveal.one_at_time"] = "逐张翻开查看结果",
            ["gacha.reveal.pending_progress"] = "第 0 / {0} 张",
            ["gacha.action.reveal_first"] = "翻开第一张",
            ["gacha.action.reveal_all"] = "查看全部",
            ["gacha.summary.title"] = "开包完成",
            ["gacha.summary.metadata"] = "{0} 张卡牌 · {1} 张新卡 · 第 {2} 包",
            ["gacha.title"] = "开启卡包",
            ["gacha.subtitle"] = "选择已安装内容、确认规则，然后逐张翻开卡牌",
            ["gacha.action.prepare"] = "准备卡包",
            ["gacha.confirm.title"] = "确认开包",
            ["gacha.confirm.body"] = "{0} × {1}\n卡牌语言：{2}\n规则：{3}\n撕开卡包时会更新收藏进度。",
            ["gacha.action.confirm_open"] = "确认开包",
            ["gacha.action.rule_source"] = "规则来源",
            ["gacha.action.tear"] = "撕开卡包",
            ["gacha.action.all_products"] = "全部卡包",
            ["gacha.action.open_another"] = "再开一包",
            ["gacha.action.choose_another"] = "选择其他卡包",
            ["gacha.odds.heading"] = "每个卡位的平均概率",
            ["gacha.odds.base_heading"] = "每个卡位按权重计算。去重和保底可能改变抽取概率。",
            ["gacha.product.metadata"] = "{0} 年 · {1} 个印刷版本 · {2}",
            ["gacha.reveal.metadata"] = "#{0} · {1} · {2} · 已拥有 {3}",
            ["main_menu.action.gacha"] = "抽卡",
            ["main_menu.action.collection"] = "收藏",
            ["main_menu.action.content"] = "内容",
            ["main_menu.action.settings"] = "设置",
            ["home.top.title"] = "主菜单",
            ["home.top.subtitle"] = "离线卡牌收藏",
            ["home.brand"] = "卡牌收藏",
            ["home.pack.choose"] = "选择卡包",
            ["home.library.installed"] = "已安装卡包",
            ["home.library.language"] = "卡片语言 · {0}",
            ["home.action.library"] = "卡包库",
            ["home.action.open"] = "打开卡包",
            ["home.action.inspect"] = "查看卡包",
            ["home.action.previous"] = "上一包",
            ["home.action.next"] = "下一包",
            ["home.action.view_all"] = "查看全部",
            ["home.action.download"] = "选择卡包资料",
            ["home.collection.title"] = "我的收藏",
            ["home.collection.unavailable"] = "收藏暂时无法载入，请重试。",
            ["home.empty.packs"] = "先选择一个卡包，开始收藏。",
            ["home.empty.collection"] = "获得的卡牌会展示在这里。",
            ["home.preview.note"] = "卡面预览 · 模拟卡包",
            ["home.nav.showcase"] = "首页",
            ["home.nav.collection"] = "收藏",
            ["home.nav.pokedex"] = "图鉴",
            ["home.request.product_unavailable"] = "这个卡包已无法用于当前卡片语言，请重新选择。",
            ["home.request.printing_unavailable"] = "这张卡片暂不可用，请检查已安装资料。",
            ["home.kicker"] = "卡牌收藏",
            ["home.title"] = "一包一包，查看卡牌收藏",
            ["home.body"] = "开启模拟卡包、查看收藏，并只安装需要的卡牌语言。",
            ["home.section.destinations"] = "选择内容",
            ["home.feature.gacha"] = "选择已安装的卡包，并逐张翻开所有卡牌。",
            ["home.feature.collection"] = "浏览已拥有卡牌、新抽到的卡牌、系列完成度。",
            ["home.feature.content"] = "安装、更新、修复或移除可下载的卡牌资料。",
            ["home.feature.settings"] = "更改语言、设置。",
            ["home.nav.home"] = "主菜单",
            ["settings.title"] = "设置",
            ["settings.hub.experience"] = "游戏体验",
            ["settings.hub.content"] = "内容与资料",
            ["settings.hub.support"] = "支持",
            ["settings.hub.feedback"] = "声音与反馈",
            ["settings.hub.connected"] = "已连接",
            ["settings.hub.not_connected"] = "未连接",
            ["settings.subtitle"] = "语言、舒适度、下载、存档与账号安全",
            ["settings.value"] = "{0}：{1}",
            ["settings.language.description"] = "界面语言只改变菜单文字；卡牌语言决定使用哪种卡牌内容。",
            ["settings.language.status.ready"] = "界面语言和卡牌语言会分别保存。",
            ["settings.language.status.saved"] = "语言偏好已保存。",
            ["settings.language.status.failed"] = "无法保存语言偏好。",
            ["settings.experience.description"] = "选择适合你的声音、触感和动画强度。",
            ["settings.experience.save_failed"] = "无法保存此偏好，设置未改变。",
            ["settings.experience.save_failed_safe"] = "无法保存此偏好，设置未改变。",
            ["settings.download.title"] = "下载",
            ["settings.download.description"] = "大型下载可以等待 Wi-Fi；每次下载仍会先显示确认。",
            ["settings.download.status.ready"] = "此政策与内容库共用。",
            ["settings.download.status.saved"] = "下载政策已保存。",
            ["settings.download.status.failed"] = "无法保存下载政策，设置未改变。",
            ["settings.diagnostics.title"] = "本地数据与诊断",
            ["settings.diagnostics.description"] = "脱敏诊断只保留在本机；是否导出或清除由你决定。",
            ["settings.diagnostics.summary"] = "{0} 个文件 · 已用 {1} · 最长保留 {2} 天／{3}。不会自动上传。",
            ["settings.diagnostics.save_protection.available"] = "本地自动存档可用。",
            ["settings.diagnostics.save_protection.active"] = "存档保护已启用；恢复成功前不会自动覆盖本地存档。",
            ["settings.diagnostics.action.export"] = "导出诊断",
            ["settings.diagnostics.action.clear"] = "清除诊断",
            ["settings.diagnostics.status.ready"] = "只会包含受控且已脱敏的诊断日志。",
            ["settings.diagnostics.status.exported_safe"] = "脱敏诊断已导出。",
            ["settings.diagnostics.status.cleared"] = "本机诊断日志已清除。",
            ["settings.diagnostics.status.cancelled"] = "已取消导出诊断。",
            ["settings.diagnostics.status.error_safe"] = "无法继续诊断操作；存档与设置未改变。",
            ["settings.diagnostics.confirm.title"] = "清除本机诊断？",
            ["settings.diagnostics.confirm.body"] = "这会永久删除本机受控诊断日志；卡片、存档、设置与已下载内容不会改变。",
            ["settings.recovery.title"] = "存档备份与恢复",
            ["settings.recovery.description"] = "导出已验证的备份，或先检查文件再导入。",
            ["settings.recovery.action.export"] = "导出备份",
            ["settings.recovery.action.preview"] = "选择备份",
            ["settings.recovery.action.confirm"] = "确认导入",
            ["settings.recovery.status.preview_ready"] = "备份已验证。确认导入将替换当前进度。",
            ["settings.recovery.status.exported_safe"] = "验证备份已导出。",
            ["settings.recovery.status.exported"] = "验证备份已导出。",
            ["settings.recovery.status.error"] = "无法完成恢复。请保留备份文件。",
            ["settings.recovery.status.imported"] = "导入完成，并已先创建安全备份。",
            ["settings.recovery.status.error_safe"] = "无法完成恢复。请保留备份文件。",
            ["settings.recovery.status.imported_safe"] = "导入完成，并已先创建安全备份。",
            ["settings.recovery.confirm.title"] = "替换当前进度？",
            ["settings.recovery.confirm.body"] = "所选备份已通过验证。导入前会先备份当前进度。",
            ["settings.account.title"] = "账号与云端",
            ["settings.account.description"] = "可恢复的 PLAYER ID 与匿名云服务状态是两件不同的事。",
            ["settings.cloud.status.resolved_safe"] = "冲突已解决，并已先创建安全备份。",
            ["settings.cloud.status.resolved"] = "冲突已解决，并已先创建安全备份。",
            ["settings.cloud.status.failed"] = "未进行任何更改。请检查两份存档后重试。",
            ["settings.cloud.status.backup_failed"] = "无法创建安全备份，因此未进行任何更改。",
            ["settings.cloud.status.failed_safe"] = "未进行任何更改。请检查两份存档后重试。",
            ["settings.cloud.status.backup_failed_safe"] = "无法创建安全备份，因此未进行任何更改。",
            ["settings.cloud.confirm.title"] = "确认存档选择",
            ["settings.cloud.confirm.body"] = "只有成功创建安全备份后，才会更新本机与云端进度。",
            ["settings.identity.status.cloud_pending_safe"] = "PLAYER ID 已就绪，但首次云端同步仍在等待。本机进度仍可使用。",
            ["settings.identity.status.cloud_pending"] = "PLAYER ID 已就绪，但首次云端同步仍在等待。本机进度仍可使用。",
            ["settings.identity.status.failed"] = "PLAYER ID 未改变。本机进度仍可使用。",
            ["settings.identity.status.failed_safe"] = "PLAYER ID 未改变。本机进度仍可使用。"
        });

        ValidateExactCoverage(collection.SharedData, JapaneseCardUiLocalization.Values);
        Apply(japanese, JapaneseCardUiLocalization.Values);

        EditorUtility.SetDirty(collection.SharedData);
        EditorUtility.SetDirty(english);
        EditorUtility.SetDirty(chinese);
        EditorUtility.SetDirty(japanese);
        EnsureAndroidAppInfo(collection);
        AssetDatabase.SaveAssets();
        Debug.Log("Language settings and localized entries are up to date.");
    }

    private static void EnsureLocalizationSettings()
    {
        LocalizationSettings settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(SettingsAssetPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<LocalizationSettings>();
            settings.name = "Universal Gacha Localization Settings";
            AssetDatabase.CreateAsset(settings, SettingsAssetPath);
        }

        if (LocalizationEditorSettings.ActiveLocalizationSettings != settings)
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;

        EditorUtility.SetDirty(settings);
    }

    private static Locale EnsureJapaneseLocale()
    {
        Locale locale = LocalizationEditorSettings.GetLocale("ja");
        if (locale != null)
            return locale;

        locale = AssetDatabase.LoadAssetAtPath<Locale>(JapaneseLocaleAssetPath);
        if (locale == null)
        {
            locale = Locale.CreateLocale("ja");
            AssetDatabase.CreateAsset(locale, JapaneseLocaleAssetPath);
        }

        LocalizationEditorSettings.AddLocale(locale);
        EditorUtility.SetDirty(locale);
        return locale;
    }

    private static void EnsureAndroidAppInfo(StringTableCollection collection)
    {
        LocalizationSettings settings = LocalizationEditorSettings.ActiveLocalizationSettings;
        SharedTableData.SharedTableEntry appNameEntry = collection.SharedData.GetEntry(AppDisplayNameKey);
        if (settings == null || appNameEntry == null)
            throw new InvalidOperationException("Localization settings and the app display-name entry are required.");

        AppInfo appInfo = LocalizationSettings.Metadata.GetMetadata<AppInfo>();
        if (appInfo == null)
        {
            appInfo = new AppInfo();
            LocalizationSettings.Metadata.AddMetadata(appInfo);
        }

        appInfo.DisplayName = new LocalizedString(
            collection.SharedData.TableCollectionNameGuid,
            appNameEntry.Id);
        EditorUtility.SetDirty(settings);
    }

    private static void Apply(StringTable table, IReadOnlyDictionary<string, string> values)
    {
        foreach (KeyValuePair<string, string> pair in values)
        {
            StringTableEntry entry = table.GetEntry(pair.Key) ?? table.AddEntry(pair.Key, pair.Value);
            entry.Value = pair.Value;
        }
    }

    private static void ValidateExactCoverage(
        SharedTableData sharedData,
        IReadOnlyDictionary<string, string> values)
    {
        if (values.Count != sharedData.Entries.Count)
            throw new InvalidOperationException(
                $"Japanese Card_UI coverage is {values.Count}/{sharedData.Entries.Count}. " +
                "Add every new shared key before reseeding localization.");

        foreach (SharedTableData.SharedTableEntry entry in sharedData.Entries)
        {
            if (!values.TryGetValue(entry.Key, out string value) || string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException(
                    $"Japanese Card_UI translation is missing for '{entry.Key}'.");
        }
    }
}
