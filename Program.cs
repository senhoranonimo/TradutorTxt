using System.Net;
using System.Text;
using TradutorTxt;

Console.OutputEncoding = Encoding.UTF8;

// ---------- Configuração ----------
// Uso: TradutorTxt [--entrada pasta] [--saida pasta] [--idioma "português do Brasil"]
//                  [--modo otimizado|fiel] [--modelo nome] [--sobrescrever] [--sem-menu]
// Sem --sem-menu, as opções abaixo aparecem num menu no console antes de executar.
string? Arg(string nome)
{
    var i = Array.IndexOf(args, nome);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

var config = new Configuracao
{
    PastaEntrada = Path.GetFullPath(Arg("--entrada") ?? "entrada"),
    PastaSaida = Path.GetFullPath(Arg("--saida") ?? "saida"),
    Idioma = Arg("--idioma") ?? "português do Brasil",
    Sobrescrever = args.Contains("--sobrescrever"),
    Otimizar = !string.Equals(Arg("--modo"), "fiel", StringComparison.OrdinalIgnoreCase),
};

if (!args.Contains("--sem-menu") && !Menu.Executar(config))
    return 1;

var pastaEntrada = config.PastaEntrada;
var pastaSaida = config.PastaSaida;
var idioma = config.Idioma;
var sobrescrever = config.Sobrescrever;
var otimizar = config.Otimizar;

Directory.CreateDirectory(pastaEntrada);
Directory.CreateDirectory(pastaSaida);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };

// ---------- Escolha do tradutor ----------
ITradutor tradutor;
try
{
    tradutor = await Inicio.EscolherTradutorAsync(http, Arg("--modelo"), cts.Token);
}
catch (OperationCanceledException)
{
    return 1;
}
catch (InvalidOperationException ex)
{
    Console.WriteLine(ex.Message);
    return 1;
}

Console.WriteLine();
Console.WriteLine($"Tradutor : {tradutor.Nome}");
Console.WriteLine($"Idioma   : {idioma}");
Console.WriteLine($"Modo     : {(otimizar ? "otimizado (traduz + enxuga tokens, com checagem)" : "fiel (só traduz)")}");
Console.WriteLine($"Entrada  : {pastaEntrada}");
Console.WriteLine($"Saída    : {pastaSaida}");
Console.WriteLine();

// ---------- Tradução dos arquivos ----------
var arquivos = Directory.EnumerateFiles(pastaEntrada, "*.txt").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
if (arquivos.Count == 0)
{
    Console.WriteLine($"Nenhum .txt encontrado. Coloque os arquivos em:\n  {pastaEntrada}\ne execute de novo.");
    return 0;
}

var traduzidos = 0;
var falhas = 0;
var ignorados = 0;
var avisos = 0;

foreach (var caminho in arquivos)
{
    if (cts.IsCancellationRequested) break;

    var nome = Path.GetFileName(caminho);
    var destino = Path.Combine(pastaSaida, nome);

    if (File.Exists(destino) && !sobrescrever)
    {
        Console.WriteLine($"[pulado]  {nome} (já existe na saída; use --sobrescrever para refazer)");
        ignorados++;
        continue;
    }

    try
    {
        var texto = await File.ReadAllTextAsync(caminho, cts.Token);
        var blocos = Divisor.Dividir(texto, tradutor.TamanhoBloco);
        var resultado = new StringBuilder(texto.Length);

        for (var i = 0; i < blocos.Count; i++)
        {
            Console.Write($"\r[traduzindo] {nome}  bloco {i + 1}/{blocos.Count}   ");
            var (traduzido, aviso) = await TraduzirBlocoAsync(tradutor, blocos[i], idioma, otimizar, cts.Token);
            resultado.Append(traduzido);

            if (aviso is not null)
            {
                Console.WriteLine($"\r[aviso]     {nome}, bloco {i + 1}: {aviso}");
                avisos++;
            }
        }

        await File.WriteAllTextAsync(destino, resultado.ToString(), new UTF8Encoding(false), cts.Token);
        Console.WriteLine($"\r[ok]         {nome}  ({blocos.Count} bloco(s), {texto.Length} → {resultado.Length} caracteres)            ");
        traduzidos++;
    }
    catch (OperationCanceledException) when (cts.IsCancellationRequested)
    {
        Console.WriteLine($"\r[cancelado] {nome}                                  ");
        break;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"\r[erro]      {nome}: {ex.Message}");
        falhas++;
    }
}

Console.WriteLine();
Console.WriteLine($"Concluído: {traduzidos} traduzido(s), {ignorados} pulado(s), {falhas} com erro, {avisos} aviso(s).");
if (avisos > 0)
    Console.WriteLine("Revise os blocos com [aviso]: ou caíram para tradução fiel, ou não passaram na checagem.");
return falhas > 0 ? 2 : 0;

// ---------- Funções auxiliares ----------
static async Task<(string Texto, string? Aviso)> TraduzirBlocoAsync(
    ITradutor tradutor, string bloco, string idioma, bool otimizar, CancellationToken ct)
{
    var miolo = bloco.Trim();
    if (miolo.Length == 0) return (bloco, null); // bloco só com espaços/linhas em branco

    // Os modelos costumam cortar espaços e quebras nas pontas; devolvemos exatamente as originais.
    var inicio = bloco.Length - bloco.TrimStart().Length;
    var fim = bloco.Length - bloco.TrimEnd().Length;
    string Montar(string traducao) => bloco[..inicio] + traducao.Trim() + bloco[(bloco.Length - fim)..];

    // 1) Tradução + otimização, com até 2 tentativas. Só vale se passar na checagem.
    string? motivoOtimizacao = null;
    if (otimizar)
    {
        for (var tentativa = 1; tentativa <= 2; tentativa++)
        {
            var otimizado = await ComRetentativaAsync(() => tradutor.TraduzirAsync(miolo, idioma, true, ct), ct);
            motivoOtimizacao = Validador.Verificar(miolo, otimizado, 0.5);
            if (motivoOtimizacao is null)
                return (Montar(otimizado), null);
        }
    }

    // 2) Tradução fiel (modo escolhido, ou fallback quando a otimização foi reprovada).
    var fiel = await ComRetentativaAsync(() => tradutor.TraduzirAsync(miolo, idioma, false, ct), ct);
    var motivoFiel = Validador.Verificar(miolo, fiel, 0.3);

    string? aviso = null;
    if (motivoOtimizacao is not null)
        aviso = $"otimização reprovada na checagem ({motivoOtimizacao}); usei tradução fiel";
    if (motivoFiel is not null)
        aviso = (aviso is null ? "" : aviso + "; ") + $"REVISAR: a tradução não passou na checagem ({motivoFiel})";

    return (Montar(fiel), aviso);
}

static async Task<string> ComRetentativaAsync(Func<Task<string>> acao, CancellationToken ct)
{
    for (var tentativa = 1; ; tentativa++)
    {
        try
        {
            return await acao();
        }
        catch (Exception ex) when (tentativa < 3 && !ct.IsCancellationRequested && ErroTransitorio(ex))
        {
            await Task.Delay(TimeSpan.FromSeconds(2 * tentativa), ct);
        }
    }
}

static bool ErroTransitorio(Exception ex)
{
    if (ex is TaskCanceledException) return true; // timeout do HttpClient
    if (ex is HttpRequestException http)
    {
        var codigo = http.StatusCode;
        return codigo is null
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout
            or HttpStatusCode.InternalServerError;
    }
    return false;
}
