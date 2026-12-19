using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Net.Http;
using System.Text;
using TL;
using WTelegram;

namespace NJMScraper
{
    class Program
    {
        private static int API_ID => int.TryParse(Environment.GetEnvironmentVariable("TG_API_ID"), out int id) ? id : 0;
        private static string API_HASH => Environment.GetEnvironmentVariable("TG_API_HASH") ?? "";
        private static string BOT_TOKEN => Environment.GetEnvironmentVariable("TG_BOT_TOKEN") ?? "";
        private static long CHANNEL_ID_BEAMNG => long.TryParse(Environment.GetEnvironmentVariable("TG_CHANNEL_ID"), out long cid) ? cid : 0;
        private static long CHANNEL_ID_ASSETTO => long.TryParse(Environment.GetEnvironmentVariable("TG_CHANNEL_ID_AC"), out long cid) && cid > 0 ? cid : 5871120309L;

        // Keep true while Beta v1 users are still active so root BeamNG files stay synced.
        // After publishing the mandatory update and deleting old root BeamNG files on GitHub, set this to false.
        private const bool MIRROR_BEAMNG_TO_ROOT_FOR_V1 = true;

        // Automatically migrate legacy '/releases/download/mods-storage/' URLs into per-category Releases (GitHub-to-GitHub, zero Telegram).
        private const bool MIGRATE_LEGACY_RELEASE_ASSETS = true;

        // GitHub Releases hard limit per release is 1000 uploaded assets.
        private const int MAX_ASSETS_PER_RELEASE = 1000;

        class ReleaseSlot
        {
            public string Tag { get; set; }
            public string UploadUrl { get; set; }
            public int AssetCount { get; set; }
            public int PartNumber { get; set; }
        }

        private static string Config(string what)
        {
            if (what == "api_id") return API_ID.ToString();
            if (what == "api_hash") return API_HASH;
            return null;
        }

        class CategoryInfo
        {
            public int TopicId { get; set; }
            public string FileName { get; set; }
            public string ImageFolder { get; set; }
            public string ReleaseTagBase { get; set; }
            public string ReleaseTitleBase { get; set; }
            public bool IsTutorialTopic { get; set; }
            public bool IsSportCarsTopic { get; set; }
            public bool IsSetupsTopic { get; set; }
            public List<CarMod> Items { get; set; } = new List<CarMod>();
        }

        class ChannelJob
        {
            public string GameTitle { get; set; }
            public long ChannelId { get; set; }
            public string OutputSubFolder { get; set; } = "";
            public bool LegacyRootMirror { get; set; } = false;
            public string ReleaseTag { get; set; } = "mods-storage";
            public string ReleaseTitle { get; set; } = "Mods Storage";
            public string AssetPrefix { get; set; } = "";
            public List<CategoryInfo> Categories { get; set; } = new List<CategoryInfo>();
        }

        static async Task Main(string[] args)
        {
            Console.WriteLine("==============================================");
            Console.WriteLine("  NJM Scraper - BeamNG & Assetto Corsa Sync   ");
            Console.WriteLine("==============================================");

            using var client = new Client(Config, new FileStream("scraper.session", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite));

            Console.WriteLine("[~] Connecting to Telegram...");
            await client.LoginBotIfNeeded(BOT_TOKEN);
            Console.WriteLine("[+] Connected successfully!");

            string githubToken = Environment.GetEnvironmentVariable("GITHUB_TOKEN");

            var jobs = new List<ChannelJob>
            {
                new ChannelJob
                {
                    GameTitle = "BeamNG.drive",
                    ChannelId = CHANNEL_ID_BEAMNG,
                    OutputSubFolder = "Games/BeamNG.drive",
                    LegacyRootMirror = MIRROR_BEAMNG_TO_ROOT_FOR_V1,
                    ReleaseTag = "mods-storage",
                    ReleaseTitle = "Mods Storage",
                    AssetPrefix = "",
                    Categories = new List<CategoryInfo>
                    {
                        new CategoryInfo { TopicId = 11, FileName = "cars.json", ImageFolder = "images_cars", ReleaseTagBase = "beamng-cars", ReleaseTitleBase = "🟠 BeamNG.drive — Normal Cars" },
                        new CategoryInfo { TopicId = 1108, FileName = "sport_cars.json", ImageFolder = "images_sport_cars", ReleaseTagBase = "beamng-sport-cars", ReleaseTitleBase = "🟠 BeamNG.drive — Sport & Drag", IsSportCarsTopic = true },
                        new CategoryInfo { TopicId = 1123, FileName = "trucks.json", ImageFolder = "images_trucks", ReleaseTagBase = "beamng-trucks", ReleaseTitleBase = "🟠 BeamNG.drive — Trucks" },
                        new CategoryInfo { TopicId = 12, FileName = "maps.json", ImageFolder = "images_maps", ReleaseTagBase = "beamng-maps", ReleaseTitleBase = "🟠 BeamNG.drive — Maps" },
                        new CategoryInfo { TopicId = 13, FileName = "mods.json", ImageFolder = "images_mods", ReleaseTagBase = "beamng-mods", ReleaseTitleBase = "🟠 BeamNG.drive — Mods" },
                        new CategoryInfo { TopicId = 14, FileName = "tires.json", ImageFolder = "images_tires", ReleaseTagBase = "beamng-tires", ReleaseTitleBase = "🟠 BeamNG.drive — Tires & Wheels" },
                        new CategoryInfo { TopicId = 16, FileName = "plates.json", ImageFolder = "images_plates", ReleaseTagBase = "beamng-plates", ReleaseTitleBase = "🟠 BeamNG.drive — Plates" },
                        new CategoryInfo { TopicId = 18, FileName = "graphics.json", ImageFolder = "images_graphics", ReleaseTagBase = "beamng-graphics", ReleaseTitleBase = "🟠 BeamNG.drive — Graphics" },
                        new CategoryInfo { TopicId = 19, FileName = "tutorials.json", ImageFolder = "images_tutorials", ReleaseTagBase = "beamng-tutorials", ReleaseTitleBase = "🟠 BeamNG.drive — Tutorials", IsTutorialTopic = true }
                    }
                },
                new ChannelJob
                {
                    GameTitle = "Assetto Corsa",
                    ChannelId = CHANNEL_ID_ASSETTO,
                    OutputSubFolder = "Games/Assetto Corsa",
                    LegacyRootMirror = false,
                    ReleaseTag = "mods-storage-ac",
                    ReleaseTitle = "Assetto Corsa Storage",
                    AssetPrefix = "ac_",
                    Categories = new List<CategoryInfo>
                    {
                        new CategoryInfo { TopicId = 2, FileName = "cars.json", ImageFolder = "images_cars", ReleaseTagBase = "ac-cars", ReleaseTitleBase = "🔴 Assetto Corsa — Normal Cars" },
                        new CategoryInfo { TopicId = 3, FileName = "sport_cars.json", ImageFolder = "images_sport_cars", ReleaseTagBase = "ac-sport-cars", ReleaseTitleBase = "🔴 Assetto Corsa — Sport & Drag", IsSportCarsTopic = true },
                        new CategoryInfo { TopicId = 7, FileName = "trucks.json", ImageFolder = "images_trucks", ReleaseTagBase = "ac-trucks", ReleaseTitleBase = "🔴 Assetto Corsa — Trucks" },
                        new CategoryInfo { TopicId = 4, FileName = "maps.json", ImageFolder = "images_maps", ReleaseTagBase = "ac-maps", ReleaseTitleBase = "🔴 Assetto Corsa — Maps" },
                        new CategoryInfo { TopicId = 5, FileName = "mods.json", ImageFolder = "images_mods", ReleaseTagBase = "ac-mods", ReleaseTitleBase = "🔴 Assetto Corsa — Mods" },
                        new CategoryInfo { TopicId = 6, FileName = "setups.json", ImageFolder = "images_setups", ReleaseTagBase = "ac-setups", ReleaseTitleBase = "🔴 Assetto Corsa — Setups", IsSetupsTopic = true },
                        new CategoryInfo { TopicId = 9, FileName = "graphics.json", ImageFolder = "images_graphics", ReleaseTagBase = "ac-graphics", ReleaseTitleBase = "🔴 Assetto Corsa — Graphics" },
                        new CategoryInfo { TopicId = 8, FileName = "tutorials.json", ImageFolder = "images_tutorials", ReleaseTagBase = "ac-tutorials", ReleaseTitleBase = "🔴 Assetto Corsa — Tutorials", IsTutorialTopic = true }
                    }
                }
            };

            foreach (var job in jobs)
            {
                if (job.ChannelId <= 0)
                {
                    Console.WriteLine($"[!] Skipping {job.GameTitle}: Channel ID not configured.");
                    continue;
                }

                try
                {
                    await ScrapeChannelAsync(client, job, githubToken);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[!] Fatal error while scraping {job.GameTitle}: {ex.Message}");
                }
            }

            Console.WriteLine("[+] Done! GitHub Actions will now commit and push the changes.");
        }

        private static string GetLocalJsonPath(ChannelJob job, CategoryInfo cat)
        {
            return string.IsNullOrEmpty(job.OutputSubFolder)
                ? cat.FileName
                : Path.Combine(job.OutputSubFolder, cat.FileName);
        }

        private static string GetLocalImageFolder(ChannelJob job, CategoryInfo cat)
        {
            string folder = cat?.ImageFolder ?? "images_other";
            return string.IsNullOrEmpty(job.OutputSubFolder)
                ? folder
                : Path.Combine(job.OutputSubFolder, folder);
        }

        private static string EscapeGitHubPath(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return "";
            return string.Join("/", relativePath
                .Replace('\\', '/')
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.EscapeDataString));
        }

        private static string GetRawGitHubImageUrl(ChannelJob job, CategoryInfo cat, string photoFileName)
        {
            if (string.IsNullOrEmpty(job.OutputSubFolder))
            {
                return $"https://raw.githubusercontent.com/NJM-2/Launcher-Data/main/{cat.ImageFolder}/{photoFileName}";
            }
            string escapedSub = EscapeGitHubPath(job.OutputSubFolder);
            return $"https://raw.githubusercontent.com/NJM-2/Launcher-Data/main/{escapedSub}/{cat.ImageFolder}/{photoFileName}";
        }

        private static string NormalizeImageUrlToJobSubFolder(string url, ChannelJob job, CategoryInfo cat)
        {
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrEmpty(job.OutputSubFolder)) return url;
            string escapedSub = EscapeGitHubPath(job.OutputSubFolder);
            string expectedPrefix = $"https://raw.githubusercontent.com/NJM-2/Launcher-Data/main/{escapedSub}/";
            if (url.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)) return url;

            string rootPrefix = $"https://raw.githubusercontent.com/NJM-2/Launcher-Data/main/{cat.ImageFolder}/";
            if (url.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string fileName = url.Substring(rootPrefix.Length);
                return $"{expectedPrefix}{cat.ImageFolder}/{fileName}";
            }
            return url;
        }

        private static string RewriteImageUrlToLegacyRoot(string url, ChannelJob job)
        {
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrEmpty(job.OutputSubFolder)) return url;
            string escapedSub = EscapeGitHubPath(job.OutputSubFolder);
            string subPrefix = $"https://raw.githubusercontent.com/NJM-2/Launcher-Data/main/{escapedSub}/";
            if (url.StartsWith(subPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return "https://raw.githubusercontent.com/NJM-2/Launcher-Data/main/" + url.Substring(subPrefix.Length);
            }
            return url;
        }

        private static void MirrorImageFileToLegacyRootIfNeeded(ChannelJob job, CategoryInfo cat, string photoFileName, string sourcePhotoPath)
        {
            if (!job.LegacyRootMirror || cat == null || string.IsNullOrEmpty(photoFileName) || !File.Exists(sourcePhotoPath)) return;
            try
            {
                Directory.CreateDirectory(cat.ImageFolder);
                string rootPhotoPath = Path.Combine(cat.ImageFolder, photoFileName);
                if (!File.Exists(rootPhotoPath))
                {
                    File.Copy(sourcePhotoPath, rootPhotoPath, overwrite: false);
                }
            }
            catch { }
        }

        private static (string InstallMode, string CleanedText) ParseInstallModeTag(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return ("", text);

            string mode = "";
            string cleaned = text;

            // Fast numeric shorthand: 1@ / @1 = manual (file only), 2@ / @2 = smart only, 3@ / @3 = both
            var numMatch = Regex.Match(cleaned, @"(?<!\w)(?:@([123])|([123])@)(?!\w)");
            if (numMatch.Success)
            {
                string digit = numMatch.Groups[1].Success ? numMatch.Groups[1].Value : numMatch.Groups[2].Value;
                if (digit == "1") mode = "manual";
                else if (digit == "2") mode = "smart";
                else if (digit == "3") mode = "both";
                cleaned = Regex.Replace(cleaned, @"(?<!\w)(?:@[123]|[123]@)(?!\w)", "");
            }

            // Also keep text hashtag support as fallback
            var manualPatterns = new[] { @"#ملف_فقط", @"#تثبيت_يدوي", @"#يدوي", @"#manual", @"#file_only", @"#download_only" };
            foreach (var pat in manualPatterns)
            {
                if (Regex.IsMatch(cleaned, pat, RegexOptions.IgnoreCase))
                {
                    if (string.IsNullOrEmpty(mode)) mode = "manual";
                    cleaned = Regex.Replace(cleaned, pat, "", RegexOptions.IgnoreCase);
                }
            }

            var smartPatterns = new[] { @"#ذكي_فقط", @"#تثبيت_ذكي", @"#smart_only", @"#smart" };
            foreach (var pat in smartPatterns)
            {
                if (Regex.IsMatch(cleaned, pat, RegexOptions.IgnoreCase))
                {
                    if (string.IsNullOrEmpty(mode)) mode = "smart";
                    cleaned = Regex.Replace(cleaned, pat, "", RegexOptions.IgnoreCase);
                }
            }

            cleaned = Regex.Replace(cleaned, @"\s{2,}", " ").Trim();
            return (mode, cleaned);
        }

        private static (string SetupCategory, int BrandId, string BrandName, string CleanedText) ParseSetupMetadata(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return ("wheel", 9, "OTHER WHEEL", text);

            string lower = text.ToLowerInvariant();
            string cleaned = text;

            // Remove generic classification hashtags from displayed title
            string[] stripTags = { @"#دركسون", @"#دركسونات", @"#يد", @"#يدات", @"#كنترولر", @"#wheel", @"#wheels", @"#controller", @"#gamepad" };
            foreach (var tag in stripTags)
            {
                cleaned = Regex.Replace(cleaned, tag, "", RegexOptions.IgnoreCase);
            }

            // Detect controller / gamepad setups first
            bool isController =
                Regex.IsMatch(lower, @"(#يد|#يدات|#كنترولر|#controller|#gamepad|#ps4|#ps5|#xbox|وزنية\s*يد|لليد|بلايستيشن|سوني|اكسبوكس|إكسبوكس|اكس\s*بوكس|dualsense|dualshock|controller|gamepad|\bps4\b|\bps5\b|\bxbox\b)");

            if (isController)
            {
                if (Regex.IsMatch(lower, @"(#ps4|#ps5|سوني|بلايستيشن|dualsense|dualshock|\bps4\b|\bps5\b)"))
                    return ("controller", 10, "PS4 / PS5", cleaned);

                if (Regex.IsMatch(lower, @"(#xbox|اكسبوكس|إكسبوكس|اكس\s*بوكس|\bxbox\b)"))
                    return ("controller", 11, "XBOX", cleaned);

                return ("controller", 12, "CONTROLLER", cleaned);
            }

            // Detect steering wheel models
            if (Regex.IsMatch(lower, @"(#t300|\bt300\b|t300rs)"))
                return ("wheel", 1, "T300", cleaned);

            if (Regex.IsMatch(lower, @"(#mozar3|#r3|موزا\s*r3|مورا\s*r3|moza\s*r3|\br3\b)"))
                return ("wheel", 2, "MOZA R3", cleaned);

            if (Regex.IsMatch(lower, @"(#mozar5|#r5|موزا\s*r5|مورا\s*r5|moza\s*r5|\br5\b)"))
                return ("wheel", 3, "MOZA R5", cleaned);

            if (Regex.IsMatch(lower, @"(#mozar9|#r9|موزا\s*r9|مورا\s*r9|moza\s*r9|\br9\b)"))
                return ("wheel", 4, "MOZA R9", cleaned);

            if (Regex.IsMatch(lower, @"(#mozar12|#r12|موزا\s*r12|مورا\s*r12|moza\s*r12|\br12\b)"))
                return ("wheel", 5, "MOZA R12", cleaned);

            if (Regex.IsMatch(lower, @"(#g29|#g920|#g923|\bg29\b|\bg920\b|\bg923\b|لوجيتك|logitech)"))
                return ("wheel", 6, "LOGITECH", cleaned);

            if (Regex.IsMatch(lower, @"(#t150|#t248|#t500|#tx|\bt150\b|\bt248\b|\bt500\b|ثراستماستر|thrustmaster)"))
                return ("wheel", 7, "THRUSTMASTER", cleaned);

            if (Regex.IsMatch(lower, @"(#fanatec|فاناتك|fanatec)"))
                return ("wheel", 8, "FANATEC", cleaned);

            return ("wheel", 9, "OTHER WHEEL", cleaned);
        }

        private static async Task ScrapeChannelAsync(Client client, ChannelJob job, string githubToken)
        {
            Console.WriteLine();
            Console.WriteLine($"==============================================");
            Console.WriteLine($"  Syncing {job.GameTitle} (Channel: {job.ChannelId})");
            Console.WriteLine($"==============================================");

            if (!string.IsNullOrEmpty(job.OutputSubFolder))
            {
                Directory.CreateDirectory(job.OutputSubFolder);
            }

            foreach (var cat in job.Categories)
            {
                string imgDir = GetLocalImageFolder(job, cat);
                if (!Directory.Exists(imgDir)) Directory.CreateDirectory(imgDir);

                // If migrating BeamNG from legacy root images_* into Games/BeamNG.drive/images_*,
                // copy any existing local images first so zero Telegram re-downloads are needed!
                if (job.LegacyRootMirror && Directory.Exists(cat.ImageFolder))
                {
                    foreach (string legacyImg in Directory.GetFiles(cat.ImageFolder))
                    {
                        string destImg = Path.Combine(imgDir, Path.GetFileName(legacyImg));
                        if (!File.Exists(destImg))
                        {
                            try { File.Copy(legacyImg, destImg, overwrite: false); } catch { }
                        }
                    }
                }

                string jsonPath = GetLocalJsonPath(job, cat);
                string sourceJsonPath = File.Exists(jsonPath)
                    ? jsonPath
                    : (job.LegacyRootMirror && File.Exists(cat.FileName) ? cat.FileName : null);

                if (!string.IsNullOrEmpty(sourceJsonPath))
                {
                    try
                    {
                        string json = File.ReadAllText(sourceJsonPath);
                        cat.Items = JsonSerializer.Deserialize<List<CarMod>>(json) ?? new List<CarMod>();

                        // Ensure every loaded item's ImagePath/ImagePaths uses the organized Games/<Game>/ URL
                        foreach (var item in cat.Items)
                        {
                            if (!string.IsNullOrEmpty(item.ImagePath))
                            {
                                item.ImagePath = NormalizeImageUrlToJobSubFolder(item.ImagePath, job, cat);
                            }
                            if (item.ImagePaths != null && item.ImagePaths.Count > 0)
                            {
                                for (int idx = 0; idx < item.ImagePaths.Count; idx++)
                                {
                                    item.ImagePaths[idx] = NormalizeImageUrlToJobSubFolder(item.ImagePaths[idx], job, cat);
                                }
                            }
                        }

                        Console.WriteLine($"[+] Loaded {cat.Items.Count} items from {sourceJsonPath}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[!] Error reading {sourceJsonPath}: {ex.Message}");
                    }
                }
            }

            int maxCachedId = 0;
            foreach (var cat in job.Categories)
            {
                if (cat.Items.Any())
                {
                    int m = cat.Items.Max(c => Math.Max(c.MessageId, c.VideoMessageId));
                    if (m > maxCachedId) maxCachedId = m;
                }
            }
            Console.WriteLine($"[+] Latest cached Message ID for {job.GameTitle}: {maxCachedId}");

            var resolvedChannels = await client.Channels_GetChannels(new InputChannel(job.ChannelId, 0));
            var actualChannel = resolvedChannels.chats.Values.OfType<Channel>().FirstOrDefault(c => c.id == job.ChannelId);

            if (actualChannel == null)
            {
                Console.WriteLine($"[!] Error: Channel {job.ChannelId} ({job.GameTitle}) not found. Make sure Bot is in the group and Admin.");
                return;
            }

            Console.WriteLine($"[~] Checking for deleted messages in {job.GameTitle}...");
            bool anyDeletions = false;
            foreach (var cat in job.Categories)
            {
                if (!cat.Items.Any()) continue;

                var existingIds = cat.Items.Select(c => c.MessageId).ToList();
                var deletedIds = new List<int>();

                for (int i = 0; i < existingIds.Count; i += 100)
                {
                    var chunk = existingIds.Skip(i).Take(100).ToList();
                    var inputIds = chunk.Select(id => new InputMessageID { id = id }).ToArray<InputMessage>();

                    try
                    {
                        var res = await client.Channels_GetMessages(actualChannel, inputIds);
                        var validIds = res.Messages.Where(m => !(m is MessageEmpty)).Select(m => m.ID).ToHashSet();
                        foreach (var reqId in chunk)
                        {
                            if (!validIds.Contains(reqId)) deletedIds.Add(reqId);
                        }
                    }
                    catch (TL.RpcException ex) when (ex.Code == 420)
                    {
                        Console.WriteLine($"[!] Flood wait for {ex.X} seconds. Waiting...");
                        await Task.Delay((ex.X + 1) * 1000);
                        i -= 100;
                    }
                    catch { }
                    await Task.Delay(2000);
                }

                if (deletedIds.Any())
                {
                    int removedCount = cat.Items.RemoveAll(c => deletedIds.Contains(c.MessageId));
                    Console.WriteLine($"[-] Removed {removedCount} deleted items from {GetLocalJsonPath(job, cat)}.");
                    anyDeletions = true;
                }
            }

            if (anyDeletions) SaveAllCategories(job);

            Console.WriteLine($"[~] Fetching new messages for {job.GameTitle}...");

            var messages = new List<Message>();
            int currentId = (maxCachedId > 0) ? maxCachedId + 1 : 1;
            int maxEmptyChunks = 5;
            int emptyChunksCount = 0;

            while (emptyChunksCount < maxEmptyChunks)
            {
                var chunkIds = new List<InputMessage>();
                for (int i = currentId; i < currentId + 100; i++)
                {
                    chunkIds.Add(new InputMessageID { id = i });
                }

                try
                {
                    var res = await client.Channels_GetMessages(actualChannel, chunkIds.ToArray());
                    var validMsgs = res.Messages.OfType<Message>().ToList();

                    if (validMsgs.Any())
                    {
                        messages.AddRange(validMsgs);
                        emptyChunksCount = 0;
                        Console.WriteLine($"[+] Fetched {validMsgs.Count} new messages.");
                    }
                    else
                    {
                        emptyChunksCount++;
                    }
                }
                catch (TL.RpcException ex) when (ex.Code == 420)
                {
                    Console.WriteLine($"[!] Flood wait for {ex.X} seconds. Waiting...");
                    await Task.Delay((ex.X + 1) * 1000);
                    continue;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[!] Chunk error: {ex.Message}");
                    break;
                }

                currentId += 100;
                await Task.Delay(2000);
            }

            messages = messages.OrderBy(m => m.id).ToList();

            if (!messages.Any())
            {
                Console.WriteLine($"[+] No new messages to process for {job.GameTitle}.");
                // Ensure initial empty JSON files and mirror folder exist so launcher reads cleanly
                SaveAllCategories(job);
            }
            else
            {
                Console.WriteLine($"[~] Processing {messages.Count} new messages for {job.GameTitle}...");

                var topicCurrentName = new Dictionary<int, string>();
                var topicCurrentPhotos = new Dictionary<int, List<string>>();
                var topicCurrentVideoMessageId = new Dictionary<int, int>();
                var topicCurrentBrand = new Dictionary<int, int>();
                var topicCurrentInstallMode = new Dictionary<int, string>();
                var topicCurrentSetupCategory = new Dictionary<int, string>();
                var topicCurrentSetupBrandName = new Dictionary<int, string>();
                int newItemsAdded = 0;

                foreach (var msg in messages)
                {
                    int topicId = 0;

                    if (msg.reply_to is MessageReplyHeader replyHeader)
                    {
                        topicId = replyHeader.reply_to_top_id != 0 ? replyHeader.reply_to_top_id : replyHeader.reply_to_msg_id;
                    }
                    if (topicId == 0) topicId = -1;

                    var targetCategory = job.Categories.FirstOrDefault(c => c.TopicId == topicId);

                    if (!topicCurrentName.ContainsKey(topicId)) topicCurrentName[topicId] = "ملف مجهول";
                    if (!topicCurrentPhotos.ContainsKey(topicId)) topicCurrentPhotos[topicId] = new List<string>();
                    if (!topicCurrentVideoMessageId.ContainsKey(topicId)) topicCurrentVideoMessageId[topicId] = 0;
                    if (!topicCurrentBrand.ContainsKey(topicId)) topicCurrentBrand[topicId] = 0;
                    if (!topicCurrentInstallMode.ContainsKey(topicId)) topicCurrentInstallMode[topicId] = "both";
                    if (!topicCurrentSetupCategory.ContainsKey(topicId)) topicCurrentSetupCategory[topicId] = "";
                    if (!topicCurrentSetupBrandName.ContainsKey(topicId)) topicCurrentSetupBrandName[topicId] = "";

                    if (!string.IsNullOrWhiteSpace(msg.message))
                    {
                        string msgText = msg.message;

                        // Parse flexible install mode tags (#ملف_فقط / #يدوي / #ذكي_فقط)
                        var (parsedMode, textAfterMode) = ParseInstallModeTag(msgText);
                        if (!string.IsNullOrEmpty(parsedMode))
                        {
                            topicCurrentInstallMode[topicId] = parsedMode;
                        }
                        msgText = textAfterMode;

                        if (targetCategory != null && targetCategory.IsSetupsTopic)
                        {
                            var (setupCat, setupBrandId, setupBrandName, textAfterSetup) = ParseSetupMetadata(msgText);
                            topicCurrentSetupCategory[topicId] = setupCat;
                            topicCurrentBrand[topicId] = setupBrandId;
                            topicCurrentSetupBrandName[topicId] = setupBrandName;
                            msgText = textAfterSetup;
                        }
                        else
                        {
                            var match = Regex.Match(msgText, @"#(\d+)|(\d+)#");
                            if (match.Success)
                            {
                                string numStr = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                                if (int.TryParse(numStr, out int id) && id >= 1 && id <= 20)
                                {
                                    topicCurrentBrand[topicId] = id;
                                    msgText = msgText.Replace(match.Value, "");
                                }
                            }
                        }

                        string parsedName = msgText.Replace("*", "").Replace("=", "").Trim();
                        if (!string.IsNullOrEmpty(parsedName))
                        {
                            topicCurrentName[topicId] = parsedName;
                        }
                    }

                    if (msg.media is MessageMediaPhoto photoMedia && photoMedia.photo is Photo photo)
                    {
                        string photoFileName = $"thumb_{msg.id}.jpg";
                        string targetImageFolder = GetLocalImageFolder(job, targetCategory);

                        if (!Directory.Exists(targetImageFolder))
                        {
                            Directory.CreateDirectory(targetImageFolder);
                        }

                        string photoPath = Path.Combine(targetImageFolder, photoFileName);
                        if (!File.Exists(photoPath))
                        {
                            Console.WriteLine($"  [~] Downloading image {photoFileName} to {targetImageFolder}...");
                            try
                            {
                                using var fs = File.Create(photoPath);
                                await client.DownloadFileAsync(photo, fs);
                            }
                            catch { }
                        }
                        MirrorImageFileToLegacyRootIfNeeded(job, targetCategory, photoFileName, photoPath);
                        topicCurrentPhotos[topicId].Add(photoFileName);

                        if (targetCategory != null && targetCategory.IsTutorialTopic)
                        {
                            if (!targetCategory.Items.Any(item => item.MessageId == msg.id))
                            {
                                string tutorialImagePath = "";
                                var tutorialImagePaths = new List<string>();
                                if (topicCurrentPhotos[topicId].Any())
                                {
                                    tutorialImagePath = GetRawGitHubImageUrl(job, targetCategory, topicCurrentPhotos[topicId].Last());
                                    foreach (var p in topicCurrentPhotos[topicId])
                                    {
                                        tutorialImagePaths.Add(GetRawGitHubImageUrl(job, targetCategory, p));
                                    }
                                }

                                var carMod = new CarMod
                                {
                                    Name = topicCurrentName[topicId],
                                    MessageId = msg.id,
                                    FileName = "",
                                    VideoMessageId = 0,
                                    BrandId = topicCurrentBrand[topicId],
                                    ImagePath = tutorialImagePath,
                                    ImagePaths = tutorialImagePaths,
                                    InstallMode = topicCurrentInstallMode[topicId]
                                };
                                targetCategory.Items.Add(carMod);
                                newItemsAdded++;

                                topicCurrentName[topicId] = "ملف مجهول";
                                topicCurrentPhotos[topicId].Clear();
                                topicCurrentBrand[topicId] = 0;
                                topicCurrentInstallMode[topicId] = "both";
                            }
                        }
                    }
                    else if (msg.media is MessageMediaDocument docMedia && docMedia.document is Document document)
                    {
                        var docFileAttr = document.attributes.OfType<DocumentAttributeFilename>().FirstOrDefault();
                        string docExt = Path.GetExtension(docFileAttr?.file_name ?? "").ToLowerInvariant();
                        bool isVideo = document.attributes.Any(a => a is DocumentAttributeVideo || a is DocumentAttributeAnimated)
                            || (!string.IsNullOrEmpty(document.mime_type) && document.mime_type.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
                            || docExt is ".mp4" or ".mov" or ".mkv" or ".webm" or ".avi" or ".m4v";
                        if (isVideo)
                        {
                            string photoFileName = $"thumb_{msg.id}.jpg";
                            string targetImageFolder = GetLocalImageFolder(job, targetCategory);

                            if (!Directory.Exists(targetImageFolder))
                            {
                                Directory.CreateDirectory(targetImageFolder);
                            }

                            string photoPath = Path.Combine(targetImageFolder, photoFileName);
                            if (!File.Exists(photoPath))
                            {
                                Console.WriteLine($"  [~] Downloading video thumbnail {photoFileName} to {targetImageFolder}...");
                                try
                                {
                                    var thumb = document.thumbs?.OfType<PhotoSize>().LastOrDefault();
                                    if (thumb != null)
                                    {
                                        using var fs = File.Create(photoPath);
                                        await client.DownloadFileAsync(document, fs, thumb);
                                    }
                                }
                                catch { }
                            }
                            MirrorImageFileToLegacyRootIfNeeded(job, targetCategory, photoFileName, photoPath);
                            topicCurrentPhotos[topicId].Add(photoFileName);
                            topicCurrentVideoMessageId[topicId] = msg.id;

                            if (targetCategory != null && targetCategory.IsTutorialTopic)
                            {
                                if (!targetCategory.Items.Any(item => item.MessageId == msg.id))
                                {
                                    string tutorialImagePath = "";
                                    var tutorialImagePaths = new List<string>();
                                    if (topicCurrentPhotos[topicId].Any())
                                    {
                                        tutorialImagePath = GetRawGitHubImageUrl(job, targetCategory, topicCurrentPhotos[topicId].Last());
                                        foreach (var p in topicCurrentPhotos[topicId])
                                        {
                                            tutorialImagePaths.Add(GetRawGitHubImageUrl(job, targetCategory, p));
                                        }
                                    }

                                    var carMod = new CarMod
                                    {
                                        Name = topicCurrentName[topicId],
                                        MessageId = msg.id,
                                        FileName = "",
                                        VideoMessageId = topicCurrentVideoMessageId[topicId],
                                        BrandId = topicCurrentBrand[topicId],
                                        ImagePath = tutorialImagePath,
                                        ImagePaths = tutorialImagePaths,
                                        InstallMode = topicCurrentInstallMode[topicId]
                                    };
                                    targetCategory.Items.Add(carMod);
                                    newItemsAdded++;

                                    topicCurrentName[topicId] = "ملف مجهول";
                                    topicCurrentPhotos[topicId].Clear();
                                    topicCurrentVideoMessageId[topicId] = 0;
                                    topicCurrentBrand[topicId] = 0;
                                    topicCurrentInstallMode[topicId] = "both";
                                }
                            }
                            continue;
                        }

                        bool alreadyExists = job.Categories.Any(c => c.Items.Any(item => item.MessageId == msg.id));
                        if (alreadyExists) continue;

                        var fileAttr = document.attributes.OfType<DocumentAttributeFilename>().FirstOrDefault();
                        string fileName = fileAttr?.file_name ?? "mod.zip";
                        double sizeMb = Math.Round(document.size / (1024.0 * 1024.0), 2);

                        string bName = "OTHER";
                        string setupCatFinal = "";

                        if (targetCategory != null && targetCategory.IsSetupsTopic)
                        {
                            setupCatFinal = string.IsNullOrEmpty(topicCurrentSetupCategory[topicId]) ? "wheel" : topicCurrentSetupCategory[topicId];
                            bName = string.IsNullOrEmpty(topicCurrentSetupBrandName[topicId]) ? "OTHER WHEEL" : topicCurrentSetupBrandName[topicId];
                            if (topicCurrentBrand[topicId] <= 0)
                            {
                                topicCurrentBrand[topicId] = setupCatFinal == "controller" ? 12 : 9;
                            }
                        }
                        else if (targetCategory != null && targetCategory.IsSportCarsTopic && topicCurrentBrand[topicId] > 0 && topicCurrentBrand[topicId] <= 18)
                        {
                            var sportBrandNames = new[] { "BMW", "MERCEDES", "FERRARI", "LAMBORGHINI", "LAND ROVER", "PORSCHE", "BENTLEY", "ROLLS ROYCE", "AUDI", "ALFA ROMEO", "BUGATTI", "KOENIGSEGG", "DODGE", "CHEVROLET", "CADILLAC", "NISSAN", "TOYOTA", "OTHER" };
                            bName = sportBrandNames[topicCurrentBrand[topicId] - 1];
                        }
                        else if (topicCurrentBrand[topicId] > 0 && topicCurrentBrand[topicId] <= 20)
                        {
                            var brandNames = new[] { "TOYOTA", "NISSAN", "LEXUS", "GMC", "HONDA", "CHEVROLET", "KIA", "DODGE", "MAZDA", "HYUNDAI", "FORD", "BMW", "MERCEDES", "AUDI", "CHRYSLER", "CADILLAC", "LAND ROVER", "SUZUKI", "GENESIS", "OTHER" };
                            bName = brandNames[topicCurrentBrand[topicId] - 1];
                        }

                        string finalImagePath = "";
                        var finalImagePaths = new List<string>();

                        if (targetCategory != null && topicCurrentPhotos[topicId].Any())
                        {
                            finalImagePath = GetRawGitHubImageUrl(job, targetCategory, topicCurrentPhotos[topicId].Last());
                            foreach (var p in topicCurrentPhotos[topicId])
                            {
                                finalImagePaths.Add(GetRawGitHubImageUrl(job, targetCategory, p));
                            }
                        }

                        var newItem = new CarMod
                        {
                            MessageId = msg.id,
                            Name = topicCurrentName[topicId],
                            BrandId = topicCurrentBrand[topicId],
                            BrandName = bName,
                            FileInfo = $"{sizeMb} MB  •  {Path.GetExtension(fileName).ToUpper().Replace(".", "")}",
                            ImagePath = finalImagePath,
                            ImagePaths = finalImagePaths,
                            VideoMessageId = topicCurrentVideoMessageId[topicId],
                            FileName = fileName,
                            InstallMode = topicCurrentInstallMode[topicId],
                            SetupCategory = setupCatFinal
                        };

                        if (targetCategory != null)
                        {
                            targetCategory.Items.Add(newItem);
                            newItemsAdded++;
                            Console.WriteLine($"  [+] Added to {GetLocalJsonPath(job, targetCategory)}: {topicCurrentName[topicId]} ({sizeMb} MB) [Mode: {newItem.InstallMode}]");
                        }

                        topicCurrentPhotos[topicId].Clear();
                        topicCurrentVideoMessageId[topicId] = 0;
                        topicCurrentBrand[topicId] = 0;
                        topicCurrentName[topicId] = "ملف مجهول";
                        topicCurrentInstallMode[topicId] = "both";
                        topicCurrentSetupCategory[topicId] = "";
                        topicCurrentSetupBrandName[topicId] = "";
                    }
                }

                if (newItemsAdded > 0)
                {
                    SaveAllCategories(job);
                }
                else
                {
                    SaveAllCategories(job);
                }
            }

            // ==========================================
            // GITHUB RELEASES AUTO-UPLOAD (PER-CATEGORY + 1000-ASSET AUTO-OVERFLOW)
            // ==========================================
            Console.WriteLine($"[~] Checking {job.GameTitle} items for GitHub Releases upload / category migration...");

            if (string.IsNullOrEmpty(githubToken))
            {
                Console.WriteLine("[!] GITHUB_TOKEN is not set. Skipping GitHub upload phase.");
                return;
            }

            using var httpClient = new HttpClient();
            httpClient.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
            httpClient.DefaultRequestHeaders.Add("User-Agent", "NJMScraper");
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {githubToken}");
            httpClient.DefaultRequestHeaders.Add("Accept", "application/vnd.github.v3+json");

            // Plain HttpClient without Authorization header for public GitHub Release redirects (S3/Azure)
            using var downloadHttpClient = new HttpClient();
            downloadHttpClient.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
            downloadHttpClient.DefaultRequestHeaders.Add("User-Agent", "NJMScraper");

            var slotCache = new Dictionary<string, ReleaseSlot>(StringComparer.OrdinalIgnoreCase);

            foreach (var cat in job.Categories)
            {
                bool catChanged = false;
                foreach (var item in cat.Items)
                {
                    bool isLegacyDownload = MIGRATE_LEGACY_RELEASE_ASSETS && IsLegacyReleaseUrl(item.DownloadUrl);
                    if (string.IsNullOrEmpty(item.DownloadUrl) || isLegacyDownload)
                    {
                        int targetMsgId = item.MessageId;
                        if (cat.IsTutorialTopic && item.VideoMessageId > 0)
                        {
                            targetMsgId = item.VideoMessageId;
                        }

                        if (targetMsgId <= 0 && !isLegacyDownload) continue;

                        string ext = cat.IsTutorialTopic
                            ? ".mp4"
                            : (!string.IsNullOrWhiteSpace(item.FileName) && !string.IsNullOrEmpty(Path.GetExtension(item.FileName))
                                ? Path.GetExtension(item.FileName)
                                : ".zip");

                        string safeName = string.IsNullOrWhiteSpace(item.FileName) ? $"mod{ext}" : item.FileName;
                        string assetName = isLegacyDownload
                            ? ExtractAssetNameFromUrl(item.DownloadUrl, $"{job.AssetPrefix}{targetMsgId}_{safeName.Replace(" ", "_")}")
                            : $"{job.AssetPrefix}{targetMsgId}_{safeName.Replace(" ", "_")}";

                        string tempFile = Path.Combine(Path.GetTempPath(), $"njm_dl_{Guid.NewGuid():N}{ext}");
                        try
                        {
                            bool downloaded = false;

                            if (isLegacyDownload)
                            {
                                Console.WriteLine($"[~] Migrating '{item.Name}' to '{cat.ReleaseTitleBase}' (GitHub -> GitHub)...");
                                downloaded = await TryDownloadUrlToFileAsync(downloadHttpClient, item.DownloadUrl, tempFile);
                            }

                            if (!downloaded && targetMsgId > 0)
                            {
                                Console.WriteLine($"[~] Process Item '{item.Name}' (MsgId: {targetMsgId}) from Telegram...");
                                var msgs = await client.Channels_GetMessages(actualChannel, new[] { new InputMessageID { id = targetMsgId } });
                                var msg = msgs.Messages.OfType<Message>().FirstOrDefault();
                                if (msg?.media is MessageMediaDocument docMedia && docMedia.document is Document doc)
                                {
                                    using var fs = File.Create(tempFile);
                                    await client.DownloadFileAsync(doc, fs);
                                    downloaded = true;
                                }
                            }

                            if (downloaded && File.Exists(tempFile) && new FileInfo(tempFile).Length > 0)
                            {
                                string contentType = cat.IsTutorialTopic ? "video/mp4" : "application/octet-stream";
                                string uploadedUrl = await UploadAssetWithOverflowAsync(httpClient, job, cat, slotCache, tempFile, assetName, contentType);
                                if (!string.IsNullOrEmpty(uploadedUrl))
                                {
                                    item.DownloadUrl = uploadedUrl;
                                    if (cat.IsTutorialTopic && item.VideoMessageId > 0)
                                    {
                                        item.VideoUrl = uploadedUrl;
                                    }
                                    catChanged = true;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"    -> Error processing '{item.Name}': {ex.Message}");
                        }
                        finally
                        {
                            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
                        }
                    }

                    // Auto-upload or migrate preview / tutorial videos to category Release (VideoUrl)
                    bool isLegacyVideo = MIGRATE_LEGACY_RELEASE_ASSETS && IsLegacyReleaseUrl(item.VideoUrl);
                    if ((item.VideoMessageId > 0 && string.IsNullOrEmpty(item.VideoUrl)) || isLegacyVideo)
                    {
                        if (cat.IsTutorialTopic && !string.IsNullOrEmpty(item.DownloadUrl) && !IsLegacyReleaseUrl(item.DownloadUrl))
                        {
                            if (item.VideoUrl != item.DownloadUrl)
                            {
                                item.VideoUrl = item.DownloadUrl;
                                catChanged = true;
                            }
                        }
                        else
                        {
                            string videoAssetName = isLegacyVideo
                                ? ExtractAssetNameFromUrl(item.VideoUrl, $"{job.AssetPrefix}video_{item.VideoMessageId}.mp4")
                                : $"{job.AssetPrefix}video_{item.VideoMessageId}.mp4";

                            string tempVidFile = Path.Combine(Path.GetTempPath(), $"njm_vid_{Guid.NewGuid():N}.mp4");
                            try
                            {
                                bool downloaded = false;

                                if (isLegacyVideo)
                                {
                                    Console.WriteLine($"[~] Migrating Video for '{item.Name}' to '{cat.ReleaseTitleBase}' (GitHub -> GitHub)...");
                                    downloaded = await TryDownloadUrlToFileAsync(downloadHttpClient, item.VideoUrl, tempVidFile);
                                }

                                if (!downloaded && item.VideoMessageId > 0)
                                {
                                    Console.WriteLine($"[~] Process Video for '{item.Name}' (VideoMsgId: {item.VideoMessageId}) from Telegram...");
                                    var vMsgs = await client.Channels_GetMessages(actualChannel, new[] { new InputMessageID { id = item.VideoMessageId } });
                                    var vMsg = vMsgs.Messages.OfType<Message>().FirstOrDefault();
                                    if (vMsg?.media is MessageMediaDocument vDocMedia && vDocMedia.document is Document vDoc)
                                    {
                                        using var fs = File.Create(tempVidFile);
                                        await client.DownloadFileAsync(vDoc, fs);
                                        downloaded = true;
                                    }
                                }

                                if (downloaded && File.Exists(tempVidFile) && new FileInfo(tempVidFile).Length > 0)
                                {
                                    string uploadedVidUrl = await UploadAssetWithOverflowAsync(httpClient, job, cat, slotCache, tempVidFile, videoAssetName, "video/mp4");
                                    if (!string.IsNullOrEmpty(uploadedVidUrl))
                                    {
                                        item.VideoUrl = uploadedVidUrl;
                                        catChanged = true;
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"    -> Video Error for '{item.Name}': {ex.Message}");
                            }
                            finally
                            {
                                try { if (File.Exists(tempVidFile)) File.Delete(tempVidFile); } catch { }
                            }
                        }
                    }
                }

                if (catChanged)
                {
                    SaveAllCategories(job);
                    Console.WriteLine($"[+] Saved updated URLs for {job.GameTitle} / {cat.FileName}.");
                }
            }
        }

        private static bool IsLegacyReleaseUrl(string url)
        {
            return !string.IsNullOrWhiteSpace(url)
                && url.Contains("/releases/download/mods-storage/", StringComparison.OrdinalIgnoreCase);
        }

        private static string ExtractAssetNameFromUrl(string url, string fallbackName)
        {
            try
            {
                var uri = new Uri(url);
                string lastSeg = uri.Segments.LastOrDefault()?.Trim('/');
                if (!string.IsNullOrWhiteSpace(lastSeg))
                {
                    return Uri.UnescapeDataString(lastSeg);
                }
            }
            catch { }
            return fallbackName;
        }

        private static async Task<bool> TryDownloadUrlToFileAsync(HttpClient downloadClient, string url, string destPath)
        {
            try
            {
                using var resp = await downloadClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                if (!resp.IsSuccessStatusCode)
                {
                    Console.WriteLine($"    -> Legacy URL returned HTTP {(int)resp.StatusCode}, falling back to Telegram...");
                    return false;
                }
                await using var netStream = await resp.Content.ReadAsStreamAsync();
                await using var fs = File.Create(destPath);
                await netStream.CopyToAsync(fs);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"    -> Legacy download error ({ex.Message}), falling back to Telegram...");
                return false;
            }
        }

        private static string GetCategoryReleaseTag(CategoryInfo cat, int partNumber)
        {
            return partNumber <= 1 ? cat.ReleaseTagBase : $"{cat.ReleaseTagBase}-part{partNumber}";
        }

        private static string GetCategoryReleaseTitle(CategoryInfo cat, int partNumber)
        {
            return partNumber <= 1 ? cat.ReleaseTitleBase : $"{cat.ReleaseTitleBase} (Part {partNumber})";
        }

        private static async Task<int> CountReleaseAssetsAsync(HttpClient httpClient, long releaseId)
        {
            int total = 0;
            for (int page = 1; page <= 12; page++)
            {
                var resp = await httpClient.GetAsync($"https://api.github.com/repos/NJM-2/Launcher-Data/releases/{releaseId}/assets?per_page=100&page={page}");
                if (!resp.IsSuccessStatusCode) break;
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                int count = doc.RootElement.GetArrayLength();
                total += count;
                if (count < 100) break;
            }
            return total;
        }

        private static async Task<ReleaseSlot> GetOrCreateWritableReleaseSlotAsync(
            HttpClient httpClient,
            ChannelJob job,
            CategoryInfo cat,
            Dictionary<string, ReleaseSlot> slotCache,
            int minPart = 1)
        {
            string cacheKey = cat.ReleaseTagBase;
            if (slotCache.TryGetValue(cacheKey, out var cached)
                && cached.PartNumber >= minPart
                && cached.AssetCount < MAX_ASSETS_PER_RELEASE)
            {
                return cached;
            }

            for (int part = Math.Max(1, minPart); part <= 50; part++)
            {
                string tag = GetCategoryReleaseTag(cat, part);
                string title = GetCategoryReleaseTitle(cat, part);

                var resp = await httpClient.GetAsync($"https://api.github.com/repos/NJM-2/Launcher-Data/releases/tags/{tag}");
                if (resp.IsSuccessStatusCode)
                {
                    var json = await resp.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    long relId = doc.RootElement.GetProperty("id").GetInt64();
                    string uploadUrl = doc.RootElement.GetProperty("upload_url").GetString().Split('{')[0];
                    int assetCount = await CountReleaseAssetsAsync(httpClient, relId);

                    if (assetCount < MAX_ASSETS_PER_RELEASE)
                    {
                        var slot = new ReleaseSlot { Tag = tag, UploadUrl = uploadUrl, AssetCount = assetCount, PartNumber = part };
                        slotCache[cacheKey] = slot;
                        Console.WriteLine($"[+] Using Release '{title}' (tag: {tag}, assets: {assetCount}/{MAX_ASSETS_PER_RELEASE}).");
                        return slot;
                    }

                    Console.WriteLine($"[~] Release '{title}' is full ({assetCount}/{MAX_ASSETS_PER_RELEASE}). Checking Part {part + 1}...");
                    continue;
                }

                Console.WriteLine($"[~] Creating Release '{title}' (tag: {tag})...");
                var createPayload = new
                {
                    tag_name = tag,
                    name = title,
                    body = $"Automated storage for {job.GameTitle} — {cat.ReleaseTitleBase} (Part {part})."
                };
                var createResp = await httpClient.PostAsync(
                    "https://api.github.com/repos/NJM-2/Launcher-Data/releases",
                    new StringContent(JsonSerializer.Serialize(createPayload), Encoding.UTF8, "application/json"));

                if (createResp.IsSuccessStatusCode)
                {
                    var json = await createResp.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    string uploadUrl = doc.RootElement.GetProperty("upload_url").GetString().Split('{')[0];
                    var slot = new ReleaseSlot { Tag = tag, UploadUrl = uploadUrl, AssetCount = 0, PartNumber = part };
                    slotCache[cacheKey] = slot;
                    Console.WriteLine($"[+] Created Release '{title}' successfully.");
                    return slot;
                }
                else
                {
                    Console.WriteLine($"[!] Failed to create Release '{tag}': " + await createResp.Content.ReadAsStringAsync());
                    return null;
                }
            }

            return null;
        }

        private static async Task<string> UploadAssetWithOverflowAsync(
            HttpClient httpClient,
            ChannelJob job,
            CategoryInfo cat,
            Dictionary<string, ReleaseSlot> slotCache,
            string localFilePath,
            string assetName,
            string contentType)
        {
            int minPart = 1;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var slot = await GetOrCreateWritableReleaseSlotAsync(httpClient, job, cat, slotCache, minPart);
                if (slot == null) return null;

                string uploadUrl = $"{slot.UploadUrl}?name={Uri.EscapeDataString(assetName)}";
                Console.WriteLine($"    -> Uploading '{assetName}' to '{slot.Tag}' ({slot.AssetCount + 1}/{MAX_ASSETS_PER_RELEASE})...");

                using var fileStream = File.OpenRead(localFilePath);
                using var content = new StreamContent(fileStream);
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);

                var uploadResponse = await httpClient.PostAsync(uploadUrl, content);
                if (uploadResponse.IsSuccessStatusCode)
                {
                    var json = await uploadResponse.Content.ReadAsStringAsync();
                    using var jsonDoc = JsonDocument.Parse(json);
                    string finalUrl = jsonDoc.RootElement.GetProperty("browser_download_url").GetString();
                    slot.AssetCount++;
                    Console.WriteLine($"    -> Success! URL: {finalUrl}");
                    return finalUrl;
                }

                string err = await uploadResponse.Content.ReadAsStringAsync();
                if (err.Contains("already_exists", StringComparison.OrdinalIgnoreCase))
                {
                    string recovered = $"https://github.com/NJM-2/Launcher-Data/releases/download/{slot.Tag}/{Uri.EscapeDataString(assetName)}";
                    Console.WriteLine($"    -> Asset already exists in '{slot.Tag}'! Recovered URL: {recovered}");
                    return recovered;
                }

                if ((int)uploadResponse.StatusCode == 422 &&
                    (err.Contains("1000", StringComparison.OrdinalIgnoreCase)
                     || err.Contains("limit", StringComparison.OrdinalIgnoreCase)
                     || err.Contains("too many", StringComparison.OrdinalIgnoreCase)))
                {
                    Console.WriteLine($"    -> Release '{slot.Tag}' reached GitHub 1000-asset limit! Advancing to Part {slot.PartNumber + 1}...");
                    slot.AssetCount = MAX_ASSETS_PER_RELEASE;
                    minPart = slot.PartNumber + 1;
                    continue;
                }

                Console.WriteLine($"    -> Upload failed ({(int)uploadResponse.StatusCode}): {err}");
                return null;
            }

            return null;
        }

        private static void SaveAllCategories(ChannelJob job)
        {
            var options = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            foreach (var cat in job.Categories)
            {
                string json = JsonSerializer.Serialize(cat.Items, options);
                string primaryPath = GetLocalJsonPath(job, cat);
                string primaryDir = Path.GetDirectoryName(primaryPath);
                if (!string.IsNullOrEmpty(primaryDir)) Directory.CreateDirectory(primaryDir);
                File.WriteAllText(primaryPath, json);

                // Temporarily keep legacy root BeamNG JSONs + images_* synced for Beta v1 users
                // until the mandatory update is published and legacy root files are cleaned up.
                if (job.LegacyRootMirror)
                {
                    var legacyItems = cat.Items.Select(item => new CarMod
                    {
                        MessageId = item.MessageId,
                        Name = item.Name,
                        BrandId = item.BrandId,
                        BrandName = item.BrandName,
                        FileInfo = item.FileInfo,
                        ImagePath = RewriteImageUrlToLegacyRoot(item.ImagePath, job),
                        ImagePaths = item.ImagePaths?.Select(p => RewriteImageUrlToLegacyRoot(p, job)).ToList(),
                        VideoMessageId = item.VideoMessageId,
                        FileName = item.FileName,
                        DownloadUrl = item.DownloadUrl,
                        VideoUrl = item.VideoUrl,
                        InstallMode = item.InstallMode,
                        SetupCategory = item.SetupCategory
                    }).ToList();

                    string legacyJson = JsonSerializer.Serialize(legacyItems, options);
                    File.WriteAllText(cat.FileName, legacyJson);
                }
            }
        }
    }

    public class CarMod
    {
        public int MessageId { get; set; }
        public string Name { get; set; }
        public int BrandId { get; set; }
        public string BrandName { get; set; }
        public string FileInfo { get; set; }
        public string ImagePath { get; set; }
        public List<string> ImagePaths { get; set; }
        public int VideoMessageId { get; set; }
        public string FileName { get; set; }
        public string DownloadUrl { get; set; }
        public string VideoUrl { get; set; }
        public string InstallMode { get; set; } = "both";
        public string SetupCategory { get; set; } = "";
    }
}
