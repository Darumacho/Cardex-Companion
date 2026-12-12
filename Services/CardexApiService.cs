using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;

namespace Cardex.Services;

// Enrichissement live (comblement de trous + découverte de nouveaux sets/cartes) depuis notre
// propre API Cardex, en complément du pipeline de secours existant (pokemontcg.io + seed TCGdex
// statique). Best-effort uniquement : aucune donnée locale n'est jamais écrasée, un échec réseau
// ne doit jamais bloquer le démarrage.
public class CardexApiService
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public CardexApiService(string apiKey)
    {
        // Le AAAA de cardex-api.dev pointe vers une IPv6 injoignable (bug DNS côté hébergement,
        // voir NOTE_CARDEX_API_IPV6.md) — sur un réseau avec IPv6 actif, laisser le résolveur par
        // défaut choisir fait pendre chaque nouvelle connexion ~75s avant de retomber sur IPv4.
        // Même contournement que CollectionSyncService : forcer la résolution en IPv4 + timeout
        // court, en attendant la correction DNS côté hébergement.
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (context, cancellationToken) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(
                    context.DnsEndPoint.Host, AddressFamily.InterNetwork, cancellationToken);
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(new IPEndPoint(addresses[0], context.DnsEndPoint.Port), cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
        _http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://cardex-api.dev/api/"),
            Timeout = TimeSpan.FromSeconds(10)
        };
        if (!string.IsNullOrEmpty(apiKey))
            _http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
    }

    public async Task<List<CardexApiSet>> GetSetsAsync()
    {
        try
        {
            var all = new List<CardexApiSet>();
            var page = 1;
            while (true)
            {
                var response = await _http.GetStringAsync($"sets?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiSet>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    // Pagine jusqu'à épuisement (certains sets, ex. swshp avec 307 cartes, dépassent les 250 de
    // la première page) — sans ça, les cartes au-delà de 250 n'étaient jamais considérées pour le
    // comblement d'images, silencieusement, puisque GetSetCardsAsync ne demandait que la page 1.
    public async Task<List<CardexApiCard>> GetSetCardsAsync(string setId)
    {
        try
        {
            var all = new List<CardexApiCard>();
            var page = 1;
            while (true)
            {
                var response = await _http.GetStringAsync($"sets/{setId}/cards?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiCard>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    // Retry avec backoff sur 429 "Too Many Requests" — confirmé en test direct le 2026-12-08 que
    // l'API Cardex rate-limite assez agressivement (jp/sets/{id}/cards notamment, quand l'utilisateur
    // clique plusieurs sets rapidement pour explorer le catalogue). Sans ça, GetStringAsync lève une
    // HttpRequestException avalée par le catch générique des appelants, qui retombent silencieusement
    // sur une liste vide sans distinguer "pas de données" de "API temporairement indisponible".
    private async Task<string> GetWithRetryAsync(string path, int maxAttempts = 4)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await _http.GetStringAsync(path);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests && attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromSeconds(1.5 * attempt));
            }
        }
    }

    // Catalogue japonais (étape 1 : consultation seule — voir [[project_japanese_sets]]). Endpoint
    // dédié confirmé en test direct le 2026-12-08 (api.cardex-api.dev/api/jp/sets), pas un paramètre
    // sur /sets — schéma différent (pas de PtcgoCode/ShortCode/Source côté sets, pas de prix côté
    // cartes, nameEn fourni directement). Même pagination que GetSetsAsync/GetSetCardsAsync.
    public async Task<List<CardexApiJpSet>> GetJpSetsAsync()
    {
        try
        {
            var all = new List<CardexApiJpSet>();
            var page = 1;
            while (true)
            {
                var response = await GetWithRetryAsync($"jp/sets?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiJpSet>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    public async Task<List<CardexApiJpCard>> GetJpSetCardsAsync(string setId)
    {
        try
        {
            var all = new List<CardexApiJpCard>();
            var page = 1;
            while (true)
            {
                var response = await GetWithRetryAsync($"jp/sets/{setId}/cards?pageSize=250&page={page}");
                var result = JsonSerializer.Deserialize<PagedResult<CardexApiJpCard>>(response, _json);
                if (result is null || result.Items.Count == 0) break;
                all.AddRange(result.Items);
                if (all.Count >= result.TotalCount) break;
                page++;
            }
            return all;
        }
        catch { return []; }
    }

    private record PagedResult<T>(List<T> Items, int TotalCount);
}

// NameEn nullable : 7 des 130 sets JP n'en ont pas encore (vérifié en test le 2026-12-08), même
// raison que CardexApiJpCard.NameEn.
public record CardexApiJpSet(string Id, string Name, string? NameEn, string Series, int Total,
    string ReleaseDate, string? LogoUrl, string? SymbolUrl, bool StandardLegal, bool ExpandedLegal);

// NameEn nullable : certains sets récents renvoient "nameEn": null (ex. "M6a") — avec un string
// non-nullable, System.Text.Json levait une exception à la désérialisation (avalée par le catch
// générique de GetJpSetCardsAsync), faisant échouer silencieusement TOUT le set concerné.
public record CardexApiJpCard(string Id, string SetId, string Name, string? NameEn, string Number,
    string? ImageSmall, string? ImageLarge, string? Rarity, string? Supertype, List<string>? Types);

public record CardexApiSet(string Id, string Name, string Series, int Total, string ReleaseDate,
    string? LogoUrl, string? SymbolUrl, bool StandardLegal, bool ExpandedLegal, string Source);

// PricesUpdatedAt délibérément absent : l'API renvoie ce champ dans des formats non-ISO8601
// incohérents selon les cartes (ex. "2026-08-29 13:31:32.867804" sans "T"/offset, vu sur
// me2pt5-1), ce qui fait planter tout le JsonSerializer.Deserialize de la page concernée — les
// appelants restampent plutôt la date à DateTime.UtcNow au moment de l'enregistrement local.
public record CardexApiCard(string Id, string SetId, string Name, string Number, string? ImageSmall,
    string? ImageLarge, string? Rarity, string? Supertype, List<string>? Subtypes, List<string>? Types,
    string Source, decimal? CardmarketLowPrice, decimal? TcgplayerLowPrice, string? CardmarketUrl,
    string? TcgplayerUrl);
