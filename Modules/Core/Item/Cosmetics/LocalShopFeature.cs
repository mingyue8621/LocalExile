using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using GameServer.Core;
using GameServer.Core.Protocol.Instance;
using static Program;

namespace GameServer.Modules.CosmeticsAndPets;

/// <summary>
/// Offline local microtransaction shop, mystery box, and salvage box handlers (<c>C→S 0x012c/0x012e/0x0130/0x0138/
/// 0x0206/0x026e</c>) backed exclusively by <c>data/client.db</c> tables and local save persistence. No outbound network
/// calls or real-money endpoints are ever contacted.
/// </summary>
public static class LocalShopFeature
{
    const string LocalGrantsKey = "cosmetics.local-grants.v1";
    /// <summary>The account's shop points (商城币), one plain unsigned value per account in its stash module data. The
    /// launcher's 充值 page writes it; a missing or unreadable value is <see cref="DefaultOfflinePoints"/>.</summary>
    const string ShopPointsKey = "cosmetics.shop-points.v1";
    const uint FirstLocalGrantId = 0x100000;
    const uint DefaultOfflinePoints = 10000;
    const int MaxLocalGrants = 500;
    /// <summary>Most cosmetics one store pack may grant. A pack id is matched by its title, so this caps a loose match.</summary>
    const int MaxPackItems = 40;
    /// <summary>The words a store pack id is built on, stripped longest-first to find the title it names.</summary>
    static readonly string[] PackSuffixes = ["Pack", "Bundle", "Set", "Box", "Armour", "Weapon", "Effect", "Mystery", "Collection"];
    const int MaxSalvageConsumed = 64;
    // BackendErrors uses one-based row numbers on the wire.
    const ushort ShopPackageDoesNotExist = 242;
    const ushort ShopPackagePurchaseFailed = 243;

    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    sealed record LocalGrant(uint Id, uint MtxTypeHash);
    sealed record LocalGrantSave(uint NextId, List<LocalGrant> Grants);

    sealed class ShopCatalog
    {
        public readonly HashSet<uint> ResolvableHashes = [];
        public readonly HashSet<uint> MysteryBoxHashes = [];
        public readonly HashSet<uint> SalvageBoxHashes = [];
        public readonly Dictionary<string, uint> PackageToHash = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, uint[]> Bundles = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<uint> MysteryRewardPool = [];
        public readonly List<uint> SalvageOutcomePool = [];
    }

    static ShopCatalog _catalog = new();

    /// <summary>The launcher's price list, <c>data/shop-catalog.json</c>: per store package id a price in shop points and
    /// whether the item is listed, plus whether every account owns every cosmetic outright. Re-read whenever the file
    /// changes, so the launcher's 商城 page applies to a running Gateway without a restart.</summary>
    static readonly string[] SettingsPaths =
        [Path.Combine("data", "shop-catalog.json"), Path.Combine(AppContext.BaseDirectory, "data", "shop-catalog.json")];
    static readonly object SettingsGate = new();
    static ShopSettings _settings = new();
    static string _settingsStamp = "";

    /// <summary>One line of the launcher's price list.</summary>
    public sealed class ShopListing
    {
        /// <summary>What this package costs in shop points; 0 charges the store page's own price.</summary>
        public uint Price { get; set; }
        /// <summary>False takes the item off the store: buying it answers 该商品已下架.</summary>
        public bool Enabled { get; set; } = true;
    }

    /// <summary>The price list file as the launcher writes it.</summary>
    public sealed class ShopSettings
    {
        /// <summary>Every account owns every cosmetic again, as the server did before the shop sold them.</summary>
        public bool GrantAllOwned { get; set; }

        /// <summary>What a product without a price of its own costs. 0 charges the store page's price instead, which is
        /// what a price list with nothing in it does.</summary>
        public uint DefaultPrice { get; set; }

        /// <summary>What 0x012d says when a purchase succeeds: <c>package</c> echoes the store id (the page closes the
        /// purchase dialog by matching it), <c>empty</c> sends nothing, anything else is sent verbatim. Read on every
        /// purchase, so it can be changed in the price list without restarting the gateway.</summary>
        public string BuyResultMessage { get; set; } = "package";

        /// <summary>The 0x012d result code: 0 is success, anything else makes the store page print the message as a
        /// failure. Read on every purchase.</summary>
        public ushort BuyResultCode { get; set; }

        public Dictionary<string, ShopListing> Items { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>This package's line, or null when the price list does not name it.</summary>
        public ShopListing? Listing(string packageId) =>
            packageId.Trim() is { Length: > 0 } id && Items.TryGetValue(id, out var listing) ? listing : null;
    }

    /// <summary>The price list, re-read when the file's stamp changes (checked on every purchase and reload).</summary>
    static ShopSettings Settings()
    {
        lock (SettingsGate)
        {
            foreach (string path in SettingsPaths)
            {
                FileInfo info;
                try { info = new FileInfo(path); }
                catch (ArgumentException) { continue; }
                if (!info.Exists) continue;
                string stamp = $"{info.FullName}|{info.LastWriteTimeUtc.Ticks}|{info.Length}";
                if (stamp == _settingsStamp) return _settings;
                try
                {
                    if (JsonSerializer.Deserialize<ShopSettings>(File.ReadAllText(path), JsonOpts) is { } parsed)
                    {
                        var items = new Dictionary<string, ShopListing>(StringComparer.OrdinalIgnoreCase);
                        foreach (var (id, listing) in parsed.Items)
                            if (id.Trim() is { Length: > 0 } key && listing is not null) items[key] = listing;
                        parsed.Items = items;
                        _settings = parsed;
                        Console.WriteLine($"[gateway] shop catalogue: {items.Count} listed price(s) from {info.FullName}");
                    }
                }
                catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
                {
                    Console.WriteLine($"[gateway] shop catalogue {path} could not be read: {e.Message}");
                }
                _settingsStamp = stamp;
                return _settings;
            }
            if (_settingsStamp.Length > 0)
            {
                _settings = new ShopSettings();
                _settingsStamp = "";
                Console.WriteLine("[gateway] shop catalogue: no price list, the store's own prices are charged");
            }
            return _settings;
        }
    }

    /// <summary>The account the purchase belongs to, for the log line the launcher's 商城 page reads back.</summary>
    static string Who(Player player) =>
        player.Character.Account is { Length: > 0 } account ? account : CharacterName(player);

    /// <summary>Eagerly loads MTX shop, mystery box, and salvage outcome tables from <c>client.db</c> at module load.</summary>
    public static void LoadData()
    {
        var catalog = new ShopCatalog();
        var gameSpecific = ClientTables.TableOrNull("MtxTypeGameSpecific");
        var mtxTypes = ClientTables.TableOrNull("MtxTypes");
        if (gameSpecific is null || mtxTypes is null)
        {
            _catalog = catalog;
            return;
        }

        // Map MtxTypeGameSpecific._row -> HASH32 and build the resolvable hash set so emitted records never fault.
        var gsHashes = new uint?[gameSpecific.Count];
        for (int i = 0; i < gameSpecific.Count; i++)
        {
            if (gameSpecific[i].LongOrNull("HASH32") is long h)
            {
                uint hash = (uint)h;
                gsHashes[i] = hash;
                catalog.ResolvableHashes.Add(hash);
            }
        }

        var mtxRowHashes = new uint?[mtxTypes.Count];
        for (int row = 0; row < mtxTypes.Count; row++)
        {
            var r = mtxTypes[row];
            if (r.LongOrNull("HASH32") is not long h) continue;
            uint hash = (uint)h;
            if (!catalog.ResolvableHashes.Contains(hash)) continue;
            mtxRowHashes[row] = hash;
            // The shop sends this SKU, which can differ from both the path and the display name.
            if (r.TextOrNull("__col18") is { Length: > 0 } sku)
                catalog.PackageToHash[sku] = hash;
            if (r.TextOrNull("Id") is { Length: > 0 } id)
            {
                catalog.PackageToHash.TryAdd(id, hash);
                int slash = id.LastIndexOf('/');
                if (slash >= 0 && slash + 1 < id.Length)
                    catalog.PackageToHash.TryAdd(id[(slash + 1)..], hash);
            }
            if (r.TextOrNull("Name") is { Length: > 0 } name)
                catalog.PackageToHash.TryAdd(name, hash);
            // The client's shop page identifies a package by the store id kept in MtxTypes."__col18"
            // (e.g. "BronzeMarionetteWeaponSkin", "TortureMace"), not by the metadata path — that is the exact
            // string 0x012c carries. Without it every weapon skin / armour skin buy answers
            // "Unknown local microtransaction package".
            if (r.TextOrNull("__col18") is { Length: > 0 } storeId)
                catalog.PackageToHash.TryAdd(storeId, hash);
        }

        if (ClientTables.TableOrNull("MysteryBoxes") is { } mysteryRows)
        {
            foreach (var r in mysteryRows)
            {
                if (r.LongOrNull("MtxTypesKey") is not long key || key < 0 || key >= mtxRowHashes.Length) continue;
                if (mtxRowHashes[(int)key] is not uint hash) continue;
                catalog.MysteryBoxHashes.Add(hash);
                if (r.TextOrNull("BoxId") is { Length: > 0 } boxId) catalog.PackageToHash[boxId] = hash;
                if (r.TextOrNull("BundleId") is { Length: > 0 } bundleId) catalog.PackageToHash[bundleId] = hash;
            }
        }

        // Only assemble verified bundles. Never infer a bundle from a shared prefix or the price field.
        foreach (string theme in new[] { "Originators", "Awakeners" })
            if (catalog.PackageToHash.TryGetValue(theme + "CharacterEffect", out uint character)
                && catalog.PackageToHash.TryGetValue(theme + "WeaponEffect", out uint weapon))
                catalog.Bundles[theme + "EffectBundle"] = [character, weapon];
        const string allflame = "MysteryPackCurseOfTheAllflameBoxBundle";
        if (catalog.PackageToHash.TryGetValue(allflame, out uint box) && catalog.MysteryBoxHashes.Contains(box))
            catalog.Bundles[allflame] = [box, box, box, box, box];

        if (ClientTables.TableOrNull("SalvageBoxes") is { } salvageRows)
        {
            foreach (var r in salvageRows)
            {
                if (r.LongOrNull("MtxType") is not long gsRow || gsRow < 0 || gsRow >= gsHashes.Length) continue;
                if (gsHashes[(int)gsRow] is not uint hash) continue;
                catalog.SalvageBoxHashes.Add(hash);
                if (r.TextOrNull("Id") is { Length: > 0 } salvageId) catalog.PackageToHash[salvageId] = hash;
            }
        }

        if (ClientTables.TableOrNull("MicrotransactionRecycleOutcomes") is { } outcomeRows)
        {
            var seen = new HashSet<uint>();
            foreach (var r in outcomeRows)
            {
                if (r.LongOrNull("Id") is not long gsRow || gsRow < 0 || gsRow >= gsHashes.Length) continue;
                if (gsHashes[(int)gsRow] is not uint hash || !catalog.ResolvableHashes.Contains(hash)) continue;
                if (seen.Add(hash)) catalog.SalvageOutcomePool.Add(hash);
            }
        }

        // Build mystery reward pool from all resolvable non-box MTX hashes so every mystery box open yields a valid item.
        foreach (var h in mtxRowHashes)
            if (h is uint hash && !catalog.MysteryBoxHashes.Contains(hash) && !catalog.SalvageBoxHashes.Contains(hash))
                catalog.MysteryRewardPool.Add(hash);

        _catalog = catalog;
    }

    /// <summary>Returns all locally granted MTX records saved on this account's stash.</summary>
    public static IReadOnlyList<InstanceMicrotransactions.Record> LocalRecordsOf(Player player)
    {
        if (!Saves.IsOpen) return [];
        var catalog = _catalog;
        var save = ReadSave(AccountStorage(player));
        return [.. save.Grants
            .Where(g => catalog.ResolvableHashes.Count == 0 || catalog.ResolvableHashes.Contains(g.MtxTypeHash))
            .Select(g => new InstanceMicrotransactions.Record(g.MtxTypeHash, StoreRecordId(g.MtxTypeHash, g.Id)))];
    }

    /// <summary>The record id the store's ALREADY OWNED marks resolve by: the <c>MtxTypes</c> row + 1 when the hash is a
    /// known cosmetic (matching <see cref="MtxCatalog"/>), else the local grant's own id. The client's store tiles mark a
    /// product owned by matching the record's id against the owned list, so a local grant has to carry the same id the
    /// base catalog would — the self-incremented local id (<see cref="FirstLocalGrantId"/>+) never matches a tile.</summary>
    static uint StoreRecordId(uint hash, uint localId) => Mtx.ByHash(hash)?.Id ?? localId;

    /// <summary>This account's shop points as the launcher's 充值 page set them, or the offline default when the account
    /// has no value yet (and while saves are closed, which the shop cannot be used with anyway).</summary>
    public static uint PointsOf(Player player)
    {
        if (!Saves.IsOpen) return DefaultOfflinePoints;
        try
        {
            string? text = AccountStorage(player).ModuleData(ShopPointsKey);
            return uint.TryParse(text?.Trim(), out uint points) ? Math.Min(points, MaxPoints) : DefaultOfflinePoints;
        }
        catch (Exception e) when (e is InvalidOperationException or IOException)
        {
            return DefaultOfflinePoints;
        }
    }

    const uint MaxPoints = 100_000_000;

    /// <summary>C→S 0x012c: shop purchase. The price is the store page's own (<c>quantityOrPrice</c>), charged against
    /// the account's shop points; the package is resolved against <c>client.db</c> and granted locally.</summary>
    public static async Task HandleBuy(Player player, InstanceShop.BuyRequest req)
    {
        if (player.Closed || player.LeavingArea) return;
        // The store front is the official web shop: its product ids are its own ("EthercraftArmourPack",
        // "CharacterSlotBundle", "UpgradeToPremiumStashTab" …) and no local table names them. A pack whose title is made
        // of cosmetics we do have is expanded to those cosmetics; a product with no local counterpart is not sold here.
        var settings = Settings();
        var listing = settings.Listing(req.PackageId);
        string who = $"{player.Connection.Remote} (acct \"{Who(player)}\")";
        if (listing is { Enabled: false })
        {
            Console.WriteLine($"[gateway] {who} <= 0x012c shop buy \"{req.PackageId}\" (extra \"{req.Extra}\"," +
                $" quantityOrPrice {req.QuantityOrPrice}, flags {req.Flags}): delisted by the launcher's price list");
            await RefuseBuy(player, "该商品已下架", $"0x012d shop buy \"{req.PackageId}\" is delisted");
            return;
        }
        var hashes = ResolvePackageHashes(req.PackageId);
        // The launcher's price wins over the store page's, so the operator sets what a purchase costs: the item's own
        // price, else the price list's default, else the store page's own price.
        uint price = listing is { Price: > 0 } own ? own.Price
            : settings.DefaultPrice > 0 ? settings.DefaultPrice
            : req.QuantityOrPrice;
        if (hashes.Count == 0)
        {
            Console.WriteLine($"[gateway] {who} <= 0x012c shop buy \"{req.PackageId}\"" +
                $" (extra \"{req.Extra}\", quantityOrPrice {price}, flags {req.Flags}): not sold on this server, nothing local matches it");
            await RefuseBuy(player, "该商品暂未上架", $"0x012d shop buy \"{req.PackageId}\" is not in the local catalogue");
            return;
        }

        uint points = PointsOf(player);
        // A cosmetic is bought once. The store page keeps offering 购买 after a purchase — its tile re-marks 已拥有 only
        // from the owned list it read when the window opened, and the list pushed after a purchase does not redraw it —
        // so a second click used to grant the same records again and charge again (live 2026-12-13 08:11: HarmonyPack
        // bought twice, five seconds apart). Refusing here is what the official server does.
        var owned = CombinedOwned(player).Select(r => r.MtxTypeHash).ToHashSet();
        var missing = hashes.Where(hash => !owned.Contains(hash)).ToList();
        if (missing.Count == 0)
        {
            Console.WriteLine($"[gateway] {who} <= 0x012c shop buy \"{req.PackageId}\": already owned, nothing to grant");
            await RefuseBuy(player, "你已拥有该商品", $"0x012d shop buy \"{req.PackageId}\" already owned");
            return;
        }
        if (price > points)
        {
            Console.WriteLine($"[gateway] {who} <= 0x012c shop buy \"{req.PackageId}\": costs {price}, the account has {points}");
            await RefuseBuy(player, $"商城币不足：需要 {price}，现有 {points}", $"0x012d shop buy \"{req.PackageId}\" costs {price} > {points}");
            return;
        }

        if (!TryGrant(player, missing, out var granted, out string? error))
        {
            await RefuseBuy(player, error ?? "无法发放该商品", $"0x012d shop buy \"{req.PackageId}\" refused: {error}");
            return;
        }
        uint remaining = SpendPoints(player, price);
        Console.WriteLine($"[gateway] {who} <= 0x012c shop buy \"{req.PackageId}\"" +
            $" (extra \"{req.Extra}\", quantityOrPrice {price}, flags {req.Flags}):" +
            $" {granted.Count} record(s) granted for {price} shop points, {remaining} left");

        // The order is the reverse-engineered one for 0x012c: the records first (one 0x0204 each, which is what the
        // panel's record lists take), then the purchase result, then the balance. Nothing may jump this queue: a 0x01f4
        // that arrives before the 0x012d result leaves the store page stuck on "购买中…".
        foreach (var record in granted)
        {
            await Send(player, InstanceMicrotransactions.RecordUpsert(record, isStore: true, isGuild: false, justReceived: true),
                $"0x0204 shop granted record {record.Id} (0x{record.MtxTypeHash:x8}) in the store list");
            await Send(player, InstanceMicrotransactions.RecordUpsert(record, isStore: false, isGuild: false, justReceived: true),
                $"0x0204 shop granted record {record.Id} (0x{record.MtxTypeHash:x8}) in the record list");
        }
        string resultMessage = settings.BuyResultMessage switch
        {
            "package" => req.PackageId,
            "empty" => "",
            "text" => "购买成功",
            _ => settings.BuyResultMessage,
        };
        await Send(player, InstanceShop.EncodeBuyResult(settings.BuyResultCode, resultMessage),
            $"0x012d shop buy succeeded (\"{req.PackageId}\", code {settings.BuyResultCode}, msg \"{resultMessage}\")");
        await Send(player, InstanceShop.EncodePoints(remaining),
            $"0x0131 local offline shop points ({remaining})");
        // And last, after the result: a store tile's 已拥有 mark is drawn from the store's own owned list (0x1f4 flags 1),
        // which the client asks for once per session and re-marks only when that list's event fires. The incremental
        // 0x0204 above fills the record lists but leaves an open store window on 购买, so the whole store list goes out
        // again here — live 2026-12-13 01:57: purchase succeeded twice and the tile still read 购买.
        await CosmeticsFeature.AnswerMtxRequest(player, InstanceMicrotransactions.Lists.StoreOwned);
        Console.WriteLine($"[gateway] {who} 0x012c answered: {granted.Count} x 0x0204," +
            $" 0x012d code {settings.BuyResultCode} msg \"{resultMessage}\", 0x0131 {remaining}," +
            $" 0x01f4 store owned list re-sent");
    }

    /// <summary>Answers a refused purchase both ways the client understands: the 0x012d result and the JSON error the
    /// store page shows.</summary>
    static async Task RefuseBuy(Player player, string message, string why)
    {
        await Send(player, InstanceShop.EncodeBuyResult(1, message), $"0x012d {why}");
        await Send(player, InstanceShop.EncodeJsonErrorMessage(message), $"0x0282 {why}");
    }

    /// <summary>Charges <paramref name="price"/> shop points and returns the balance left (unchanged when the write
    /// fails).</summary>
    static uint SpendPoints(Player player, uint price)
    {
        uint remaining = PointsOf(player);
        if (price == 0 || !Saves.IsOpen) return remaining;
        try
        {
            AccountStorage(player).ChangeModuleData(ShopPointsKey, text =>
            {
                uint current = uint.TryParse(text?.Trim(), out uint points) ? Math.Min(points, MaxPoints) : DefaultOfflinePoints;
                if (price > current) return null;
                remaining = current - price;
                return remaining.ToString(CultureInfo.InvariantCulture);
            });
        }
        catch (Exception e) when (e is InvalidOperationException or IOException)
        {
            Console.WriteLine($"[gateway] shop points write failed: {e.GetType().Name}: {e.Message}");
        }
        return remaining;
    }

    /// <summary>Writes one local grant per hash in one save transaction, so a pack is granted whole or not at all.</summary>
    static bool TryGrant(Player player, IReadOnlyList<uint> hashes, out List<InstanceMicrotransactions.Record> granted, out string? error)
    {
        granted = [];
        error = null;
        if (!Saves.IsOpen)
        {
            error = "本地外观存档不可用";
            return false;
        }
        var made = new List<InstanceMicrotransactions.Record>(hashes.Count);
        string? failure = null;
        var stash = AccountStorage(player);
        bool changed = stash.ChangeModuleData(LocalGrantsKey, text =>
        {
            var save = Deserialize(text);
            if (save.Grants.Count + hashes.Count > MaxLocalGrants)
            {
                failure = $"本地外观上限（{MaxLocalGrants}）已满";
                return null;
            }
            uint nextId = Math.Max(FirstLocalGrantId, save.NextId);
            foreach (uint hash in hashes) made.Add(new InstanceMicrotransactions.Record(hash, nextId++));
            return JsonSerializer.Serialize(new LocalGrantSave(nextId,
                [.. save.Grants, .. made.Select(r => new LocalGrant(r.Id, r.MtxTypeHash))]), JsonOpts);
        });
        if (!changed)
        {
            error = failure ?? "无法写入本地外观存档";
            return false;
        }
        granted = made;
        return true;
    }

    /// <summary>Every cosmetic a store package grants: the one row its id names, or — when the id is one of the store's
    /// own pack ids — every cosmetic whose store id or name carries the pack's title ("EthercraftArmourPack" →
    /// the Ethercraft skins, "OriginatorsEffectBundle" → the Originator's effects). Empty when it names nothing local
    /// ("CharacterSlotBundle", "UpgradeToPremiumStashTab": account features, not cosmetics).</summary>
    static IReadOnlyList<uint> ResolvePackageHashes(string packageId)
    {
        if (ResolvePackageHash(packageId) is uint exact) return [exact];
        foreach (string stem in PackStems(packageId))
        {
            var hashes = new List<uint>();
            var seen = new HashSet<uint>();
            foreach (var (key, hash) in _catalog.PackageToHash)
                if (key.Contains(stem, StringComparison.OrdinalIgnoreCase) && seen.Add(hash))
                    hashes.Add(hash);
            if (hashes.Count > 0)
                return hashes.Count <= MaxPackItems ? hashes : [.. hashes.Take(MaxPackItems)];
        }
        return [];
    }

    /// <summary>Resolves one store package id to a single cosmetic hash, or null when it names nothing local.</summary>
    static uint? ResolvePackageHash(string packageId)
    {
        if (string.IsNullOrWhiteSpace(packageId)) return null;
        string trimmed = packageId.Trim();
        var catalog = _catalog;
        if (catalog.PackageToHash.TryGetValue(trimmed, out uint h)) return h;
        if (uint.TryParse(trimmed, out uint numeric))
        {
            if (catalog.ResolvableHashes.Contains(numeric)) return numeric;
            if (Mtx.Find(numeric) is { } rec && (catalog.ResolvableHashes.Count == 0 || catalog.ResolvableHashes.Contains(rec.MtxTypeHash)))
                return rec.MtxTypeHash;
        }
        return null;
    }

    /// <summary>The title a store pack id is built on, longest first: "EthercraftArmourPack" → "EthercraftArmour",
    /// "Ethercraft"; "OriginatorsEffectBundle" → "OriginatorsEffect", "Originators".</summary>
    static IEnumerable<string> PackStems(string packageId)
    {
        string stem = packageId.Trim();
        foreach (string suffix in PackSuffixes)
        {
            if (stem.Length <= suffix.Length + 3 || !stem.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
            stem = stem[..^suffix.Length];
            if (stem.Length >= 4) yield return stem;
        }
    }

    /// <summary>C→S 0x012e: local offline shop/inventory reload.</summary>
    public static async Task HandleReload(Player player)
    {
        if (player.Closed || player.LeavingArea) return;
        Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x012e local shop reload");
        var owned = CosmeticsFeature.WithEquippedFlags(player, CombinedOwned(player));
        uint points = PointsOf(player);
        await Send(player, InstanceShop.EncodePoints(points),
            $"0x0131 local offline shop points ({points})");
        await Send(player, InstanceShop.EncodePaymentPackagesResult(0, "{\"packages\":[]}"),
            "0x0132 local offline shop payment packages (empty)");
        await Send(player, InstanceMicrotransactions.Added(owned, InstanceMicrotransactions.Records),
            $"0x01f4 shop reload: {owned.Count} record(s)");
        await Send(player, InstanceMicrotransactions.Added(owned, InstanceMicrotransactions.StoreOwned),
            $"0x01f4 shop reload store list: {owned.Count} record(s)");
    }

    /// <summary>C→S 0x0130: offline shipping quote — responds locally with zero cost and makes no network calls.</summary>
    public static async Task HandleShippingQuote(Player player, InstanceShop.FourStringsRequest req)
    {
        if (player.Closed || player.LeavingArea) return;
        Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x0130 local offline shipping quote");
        await Send(player, InstanceShop.EncodeShippingQuote(0, "{\"cost\":0}"),
            "0x0133 local offline shipping quote");
    }

    /// <summary>C→S 0x0138: real-money checkout is disabled on local offline servers; replies cleanly without network I/O.</summary>
    public static async Task HandlePlaceOrder(Player player, InstanceShop.FourStringsRequest req)
    {
        if (player.Closed || player.LeavingArea) return;
        Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x0138 offline checkout refused");
        await Send(player, InstanceShop.EncodeJsonErrorMessage("Real-money store checkout is unavailable on local servers."),
            "0x0282 local offline checkout refused");
        await Send(player, InstanceShop.EncodeOrderResult(1),
            "0x0139 local offline checkout order result (disabled)");
    }

    /// <summary>C→S 0x0206: open an owned Mystery Box locally using <c>client.db</c> tables.</summary>
    public static async Task HandleOpenMysteryBox(Player player, uint recordId)
    {
        if (player.Closed || player.LeavingArea) return;
        if (await GameEvents.RunOpenMysteryBox(player, recordId)) return;
        var catalog = _catalog;
        var found = FindOwnedBox(player, recordId);
        if (found is null || !catalog.MysteryBoxHashes.Contains(found.Value.Record.MtxTypeHash) || catalog.MysteryRewardPool.Count == 0)
        {
            Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x0206 open mystery box {recordId}: invalid box record");
            await Send(player, InstanceShop.EncodeJsonErrorMessage("That item is not an openable mystery box."),
                $"0x0282 invalid mystery box record {recordId}");
            return;
        }

        uint rewardHash = catalog.MysteryRewardPool[RandomNumberGenerator.GetInt32(catalog.MysteryRewardPool.Count)];
        uint[] requiredLocal = found.Value.IsLocal ? [recordId] : [];
        if (!TryConsumeAndGrant(player, requiredLocal, rewardHash, out var reward, out string? error) || reward is null)
        {
            await Send(player, InstanceShop.EncodeJsonErrorMessage(error ?? "That mystery box is no longer available."),
                $"0x0282 mystery box open refused ({recordId})");
            return;
        }
        Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x0206 opened mystery box {recordId}: reward record {reward.Id} (0x{reward.MtxTypeHash:x8})");
        if (found.Value.IsLocal)
            await Send(player, InstanceMicrotransactions.RecordRemove(recordId), $"0x0205 consumed local mystery box {recordId}");
        await Send(player, InstanceMicrotransactions.RecordUpsert(CosmeticsFeature.WithTrackerStats(player, reward), isStore: false, isGuild: false, justReceived: true),
            $"0x0204 mystery box reward record {reward.Id} (0x{reward.MtxTypeHash:x8})");
    }

    /// <summary>C→S 0x026e: open a Salvage Box locally, rolling a resolvable outcome from <c>MicrotransactionRecycleOutcomes</c>.</summary>
    public static async Task HandleOpenSalvageBox(Player player, InstanceShop.OpenSalvageBoxRequest req)
    {
        if (player.Closed || player.LeavingArea) return;
        var catalog = _catalog;
        var box = FindOwnedBox(player, req.BoxRecordId);
        var pool = catalog.SalvageOutcomePool.Count > 0 ? catalog.SalvageOutcomePool : catalog.MysteryRewardPool;
        if (box is null || !catalog.SalvageBoxHashes.Contains(box.Value.Record.MtxTypeHash)
            || req.ConsumedRecordIds.Count is 0 or > MaxSalvageConsumed || pool.Count == 0)
        {
            Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x026e open salvage box {req.BoxRecordId} ({req.ConsumedRecordIds.Count} item(s)): invalid");
            await Send(player, InstanceShop.EncodeJsonErrorMessage("Unable to salvage the selected microtransactions."),
                $"0x0282 invalid salvage box request {req.BoxRecordId}");
            return;
        }

        // Validate every sacrificed record: distinct, not the salvage box itself, and actually owned by the player.
        var seenConsumed = new HashSet<uint>();
        var localIdsToRemove = new List<uint>();
        if (box.Value.IsLocal) localIdsToRemove.Add(req.BoxRecordId);
        foreach (uint consumedId in req.ConsumedRecordIds)
        {
            if (consumedId == req.BoxRecordId || !seenConsumed.Add(consumedId))
            {
                await Send(player, InstanceShop.EncodeJsonErrorMessage("Duplicate or invalid microtransaction selected for salvage."),
                    $"0x0282 invalid salvage consumed id {consumedId}");
                return;
            }
            var ownedItem = FindOwnedBox(player, consumedId);
            if (ownedItem is null)
            {
                await Send(player, InstanceShop.EncodeJsonErrorMessage("Selected microtransaction is not owned."),
                    $"0x0282 unowned salvage consumed id {consumedId}");
                return;
            }
            if (ownedItem.Value.IsLocal) localIdsToRemove.Add(consumedId);
        }

        uint rewardHash = pool[RandomNumberGenerator.GetInt32(pool.Count)];
        if (!TryConsumeAndGrant(player, localIdsToRemove, rewardHash, out var reward, out string? error) || reward is null)
        {
            await Send(player, InstanceShop.EncodeJsonErrorMessage(error ?? "Selected microtransaction is no longer available."),
                $"0x0282 salvage box atomic check failed ({req.BoxRecordId})");
            return;
        }
        Console.WriteLine($"[gateway] {player.Connection.Remote} <= 0x026e opened salvage box {req.BoxRecordId} ({req.ConsumedRecordIds.Count} sacrificed): reward record {reward.Id} (0x{reward.MtxTypeHash:x8})");
        foreach (uint removed in localIdsToRemove)
            await Send(player, InstanceMicrotransactions.RecordRemove(removed), $"0x0205 removed local salvaged record {removed}");
        await Send(player, InstanceMicrotransactions.RecordUpsert(CosmeticsFeature.WithTrackerStats(player, reward), isStore: false, isGuild: false, justReceived: true),
            $"0x0204 salvage box reward record {reward.Id} (0x{reward.MtxTypeHash:x8})");
    }

    /// <summary>What this account owns: its own grants, or — while the launcher's price list says every account owns
    /// everything — the whole catalogue. The base catalogue is otherwise not handed out: that left the shop with nothing to
    /// sell, but <see cref="MtxCatalog"/> still knows every resolvable record, so the client names and draws what was
    /// bought.</summary>
    public static IReadOnlyList<InstanceMicrotransactions.Record> CombinedOwned(Player player) =>
        GameEvents.CosmeticsOwnedBy(player, Settings().GrantAllOwned ? Mtx.Owned : LocalRecordsOf(player));

    /// <summary>Resolves an owned record from either local grants or the base catalog.</summary>
    public static InstanceMicrotransactions.Record? FindRecord(Player player, uint recordId) =>
        GameEvents.OwnedCosmetics.Any ? CombinedOwned(player).FirstOrDefault(r => r.Id == recordId)
        : recordId >= FirstLocalGrantId
            ? LocalRecordsOf(player).FirstOrDefault(r => r.Id == recordId)
            : Mtx.Find(recordId);

    /// <summary>Resolves a saved cosmetic pick against owned/local grants first, then the base catalog.</summary>
    public static InstanceMicrotransactions.Record? ResolveSaved(Player player, CharacterSaves.SavedCosmetic saved)
    {
        if ((saved.Record >= FirstLocalGrantId || (GameEvents.OwnedCosmetics.Any && saved.Record != 0))
            && FindRecord(player, saved.Record) is { } owned
            && (saved.Hash is null || owned.MtxTypeHash == saved.Hash))
            return owned;
        var resolved = Mtx.Resolve(saved);
        if (resolved is not null && GameEvents.OwnedCosmetics.Any)
        {
            var allOwned = CombinedOwned(player);
            return allOwned.FirstOrDefault(r => r.Id == resolved.Id)
                ?? allOwned.FirstOrDefault(r => r.MtxTypeHash == resolved.MtxTypeHash);
        }
        return resolved;
    }

    static uint[] ResolvePackage(string packageId)
    {
        if (string.IsNullOrWhiteSpace(packageId)) return [];
        string trimmed = packageId.Trim();
        var catalog = _catalog;
        if (catalog.Bundles.TryGetValue(trimmed, out var bundle)) return bundle;
        if (catalog.PackageToHash.TryGetValue(trimmed, out uint h)) return [h];
        if (uint.TryParse(trimmed, out uint numeric))
        {
            if (catalog.ResolvableHashes.Contains(numeric)) return [numeric];
            if (Mtx.Find(numeric) is { } rec && (catalog.ResolvableHashes.Count == 0 || catalog.ResolvableHashes.Contains(rec.MtxTypeHash)))
                return [rec.MtxTypeHash];
        }
        return [];
    }

    static (InstanceMicrotransactions.Record Record, bool IsLocal)? FindOwnedBox(Player player, uint recordId)
    {
        if (recordId >= FirstLocalGrantId)
        {
            var local = LocalRecordsOf(player).FirstOrDefault(r => r.Id == recordId);
            return local is not null ? (local, true) : null;
        }
        return Mtx.Find(recordId) is { } rec ? (rec, false) : null;
    }

    static bool TryConsumeAndGrant(Player player, IReadOnlyList<uint> requiredLocalIds, uint rewardHash,
        out InstanceMicrotransactions.Record? granted, out string? error)
    {
        bool ok = TryGrantBatch(player, requiredLocalIds, [rewardHash], out var records, out error);
        granted = ok ? records[0] : null;
        return ok;
    }

    static bool TryGrantBatch(Player player, IReadOnlyList<uint> requiredLocalIds, uint[] rewards,
        out InstanceMicrotransactions.Record[] records, out string? error)
    {
        int count = rewards.Length;
        records = [];
        error = null;
        if (!Saves.IsOpen)
        {
            error = "Local microtransaction storage is unavailable.";
            return false;
        }
        uint newId = FirstLocalGrantId;
        string? failure = null;
        var stash = AccountStorage(player);
        bool changed = stash.ChangeModuleData(LocalGrantsKey, text =>
        {
            var save = Deserialize(text);
            if (requiredLocalIds.Count > 0)
            {
                var present = save.Grants.Select(g => g.Id).ToHashSet();
                foreach (uint reqId in requiredLocalIds)
                {
                    if (!present.Contains(reqId))
                    {
                        failure = "Selected microtransaction record is no longer available.";
                        return null;
                    }
                }
                var removeSet = requiredLocalIds.ToHashSet();
                save.Grants.RemoveAll(g => removeSet.Contains(g.Id));
            }
            if (count <= 0 || count > MaxLocalGrants - save.Grants.Count)
            {
                failure = $"Local microtransaction grant limit ({MaxLocalGrants}) reached.";
                return null;
            }
            ulong nextId = Math.Max(FirstLocalGrantId, save.NextId);
            foreach (var g in save.Grants)
                if ((ulong)g.Id + 1 > nextId) nextId = (ulong)g.Id + 1;
            if (nextId > uint.MaxValue - (ulong)count)
            {
                failure = "Local microtransaction record IDs are unavailable.";
                return null;
            }
            newId = (uint)nextId;
            for (uint i = 0; i < count; i++)
                save.Grants.Add(new LocalGrant(newId + i, rewards[i]));
            var next = new LocalGrantSave(newId + (uint)count, save.Grants);
            return JsonSerializer.Serialize(next, JsonOpts);
        });
        if (!changed)
        {
            error = failure ?? "Unable to update local microtransaction records.";
            return false;
        }
        records = new InstanceMicrotransactions.Record[count];
        for (uint i = 0; i < count; i++)
            records[i] = new InstanceMicrotransactions.Record(rewards[i], newId + i);
        return true;
    }

    static AccountStash AccountStorage(Player player) =>
        AccountStash.For(player.Character.Account ?? CharacterName(player), Program.Items ?? ItemsFor(player));

    static LocalGrantSave ReadSave(AccountStash stash) => Deserialize(stash.ModuleData(LocalGrantsKey));

    static LocalGrantSave Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new(FirstLocalGrantId, []);
        try
        {
            var parsed = JsonSerializer.Deserialize<LocalGrantSave>(json, JsonOpts);
            return parsed is null ? new(FirstLocalGrantId, []) : new(Math.Max(FirstLocalGrantId, parsed.NextId), parsed.Grants ?? []);
        }
        catch (JsonException) { return new(FirstLocalGrantId, []); }
    }
}
