namespace TradutorTxt;

internal sealed class Configuracao
{
    public string PastaEntrada { get; set; } = "";
    public string PastaSaida { get; set; } = "";
    public string Idioma { get; set; } = "português do Brasil";
    public bool Otimizar { get; set; } = true;
    public bool Sobrescrever { get; set; }
}

/// <summary>Menu no console para ajustar as opções antes de começar a traduzir.</summary>
internal static class Menu
{
    private static readonly string[] Idiomas =
    [
        "português do Brasil",
        "English",
        "español",
        "français",
        "deutsch",
        "italiano",
    ];

    /// <summary>Retorna true para iniciar a tradução, false para sair.</summary>
    public static bool Executar(Configuracao c)
    {
        while (true)
        {
            var qtd = ContarTxt(c.PastaEntrada);

            Console.WriteLine();
            Console.WriteLine("=== TradutorTxt ===");
            Console.WriteLine($"  1) Pasta de entrada : {c.PastaEntrada}  ({qtd} arquivo(s) .txt)");
            Console.WriteLine($"  2) Pasta de saída   : {c.PastaSaida}");
            Console.WriteLine($"  3) Idioma de destino: {c.Idioma}");
            Console.WriteLine($"  4) Modo             : {(c.Otimizar ? "otimizado (traduz + enxuga tokens, com checagem)" : "fiel (só traduz)")}");
            Console.WriteLine($"  5) Sobrescrever     : {(c.Sobrescrever ? "sim" : "não (pula arquivos que já existem na saída)")}");
            Console.WriteLine("  Enter) Iniciar    0) Sair");
            Console.Write("Opção: ");

            var op = Console.ReadLine();
            if (op is null) return false; // entrada encerrada
            op = op.Trim();

            switch (op)
            {
                case "":
                    if (qtd == 0)
                    {
                        Console.WriteLine($"Nenhum .txt em '{c.PastaEntrada}'. Coloque os arquivos lá ou altere a pasta (opção 1).");
                        break;
                    }
                    return true;
                case "0":
                    return false;
                case "1":
                    c.PastaEntrada = PerguntarPasta("Pasta de entrada", c.PastaEntrada);
                    break;
                case "2":
                    c.PastaSaida = PerguntarPasta("Pasta de saída", c.PastaSaida);
                    break;
                case "3":
                    c.Idioma = EscolherIdioma(c.Idioma);
                    break;
                case "4":
                    c.Otimizar = !c.Otimizar;
                    break;
                case "5":
                    c.Sobrescrever = !c.Sobrescrever;
                    break;
                default:
                    Console.WriteLine("Opção inválida.");
                    break;
            }
        }
    }

    private static int ContarTxt(string pasta)
    {
        try
        {
            return Directory.Exists(pasta) ? Directory.EnumerateFiles(pasta, "*.txt").Count() : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static string PerguntarPasta(string rotulo, string atual)
    {
        Console.Write($"{rotulo} [{atual}]: ");
        var resposta = Console.ReadLine()?.Trim().Trim('"');
        if (string.IsNullOrEmpty(resposta)) return atual;
        try
        {
            return Path.GetFullPath(resposta);
        }
        catch (Exception)
        {
            Console.WriteLine("Caminho inválido; mantive o anterior.");
            return atual;
        }
    }

    private static string EscolherIdioma(string atual)
    {
        Console.WriteLine("Idioma de destino:");
        for (var i = 0; i < Idiomas.Length; i++)
            Console.WriteLine($"  {i + 1}) {Idiomas[i]}");
        Console.WriteLine($"  {Idiomas.Length + 1}) Outro (digitar)");
        Console.Write($"Escolha [1-{Idiomas.Length + 1}] (Enter = manter '{atual}'): ");

        var entrada = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(entrada)) return atual;

        if (int.TryParse(entrada, out var n))
        {
            if (n >= 1 && n <= Idiomas.Length) return Idiomas[n - 1];
            if (n == Idiomas.Length + 1)
            {
                Console.Write("Idioma: ");
                var outro = Console.ReadLine()?.Trim();
                return string.IsNullOrEmpty(outro) ? atual : outro;
            }
            Console.WriteLine("Opção inválida; mantive o idioma anterior.");
            return atual;
        }

        return entrada; // digitou o nome do idioma direto
    }
}
