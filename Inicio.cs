using System.Text;

namespace TradutorTxt;

internal static class Inicio
{
    public static async Task<ITradutor> EscolherTradutorAsync(HttpClient http, string? modeloPedido, CancellationToken ct)
    {
        Console.WriteLine("Procurando o Ollama local...");
        var modelos = await OllamaTradutor.ListarModelosAsync(http, ct);

        if (modelos is { Count: > 0 })
        {
            var modelo = modeloPedido is not null && modelos.Contains(modeloPedido)
                ? modeloPedido
                : EscolherModelo(modelos, modeloPedido);
            return new OllamaTradutor(http, modelo);
        }

        Console.WriteLine(modelos is null
            ? "Ollama local não encontrado."
            : "O Ollama está rodando, mas não tem nenhum modelo instalado (use: ollama pull <modelo>).");

        Console.WriteLine("Vou usar uma API na nuvem (formato compatível com a OpenAI).");

        var chave = Environment.GetEnvironmentVariable("TRADUTOR_API_KEY");
        if (string.IsNullOrWhiteSpace(chave))
            chave = LerSecreto("Chave de API: ");
        if (string.IsNullOrWhiteSpace(chave))
            throw new InvalidOperationException("Sem Ollama e sem chave de API, não há como traduzir.");

        var urlBase = Perguntar("URL base da API", "https://api.openai.com/v1");
        var modeloApi = Perguntar("Modelo", "gpt-4o-mini");
        return new ApiTradutor(http, urlBase, chave.Trim(), modeloApi);
    }

    private static string EscolherModelo(List<string> modelos, string? pedido)
    {
        if (pedido is not null)
            Console.WriteLine($"Modelo '{pedido}' não está instalado no Ollama.");

        if (modelos.Count == 1)
            return modelos[0];

        Console.WriteLine("Modelos instalados no Ollama:");
        for (var i = 0; i < modelos.Count; i++)
            Console.WriteLine($"  {i + 1}) {modelos[i]}");

        while (true)
        {
            Console.Write($"Escolha o modelo [1-{modelos.Count}] (Enter = 1): ");
            var entrada = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(entrada)) return modelos[0];
            if (int.TryParse(entrada, out var n) && n >= 1 && n <= modelos.Count)
                return modelos[n - 1];
        }
    }

    private static string Perguntar(string pergunta, string padrao)
    {
        Console.Write($"{pergunta} [{padrao}]: ");
        var resposta = Console.ReadLine();
        return string.IsNullOrWhiteSpace(resposta) ? padrao : resposta.Trim();
    }

    private static string LerSecreto(string pergunta)
    {
        Console.Write(pergunta);
        if (Console.IsInputRedirected)
            return Console.ReadLine() ?? "";

        var sb = new StringBuilder();
        while (true)
        {
            var tecla = Console.ReadKey(intercept: true);
            if (tecla.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return sb.ToString();
            }
            if (tecla.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0) sb.Length--;
            }
            else if (!char.IsControl(tecla.KeyChar))
            {
                sb.Append(tecla.KeyChar);
            }
        }
    }
}
