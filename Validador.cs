using System.Text.RegularExpressions;

namespace TradutorTxt;

/// <summary>
/// Checagem automática anti-corrupção: tudo que é "crítico" no original (placeholders, tags, URLs,
/// blocos de código, números) precisa continuar no resultado, e o resultado não pode encolher demais.
/// Não mede o significado, só detecta perdas estruturais.
/// </summary>
public static class Validador
{
    private static readonly Regex[] Padroes =
    [
        new(@"\{\{[^{}\n]*\}\}"),                      // {{variavel}}
        new(@"\{[A-Za-z_][\w.\-]*\}"),                 // {variavel}
        new(@"\$\{[^}\n]*\}"),                         // ${variavel}
        new(@"\[\[[^\]\n]*\]\]"),                      // [[variavel]]
        new(@"%\d*\$?[sd]"),                           // %s, %d, %1$s
        new(@"</?[A-Za-z_][\w\-]*(?:\s[^<>\n]*)?/?>"), // tags XML/HTML
        new(@"https?://[^\s)>\]""']+"),                // URLs
        new(@"```"),                                   // cercas de código
    ];

    private static readonly Regex Numeros = new(@"\d+(?:[.,]\d+)*");

    /// <summary>Retorna null se estiver tudo certo, ou o motivo da reprovação.</summary>
    /// <param name="razaoMinima">Tamanho mínimo do resultado em relação ao original (0.5 = 50%).</param>
    public static string? Verificar(string original, string resultado, double razaoMinima)
    {
        if (string.IsNullOrWhiteSpace(resultado))
            return "resposta vazia";

        if (original.Trim().Length >= 40 && string.Equals(original.Trim(), resultado.Trim(), StringComparison.Ordinal))
            return "resultado idêntico ao original (nada foi traduzido)";

        var razao = (double)resultado.Trim().Length / Math.Max(1, original.Trim().Length);
        if (razao < razaoMinima)
            return $"resultado com apenas {razao:P0} do tamanho original";

        var esperado = Contar(original);
        var obtido = Contar(resultado);

        var faltando = new List<string>();
        foreach (var (item, qtd) in esperado)
        {
            obtido.TryGetValue(item, out var qtdObtida);
            if (qtdObtida < qtd)
                faltando.Add(item);
        }

        if (faltando.Count == 0)
            return null;

        var amostra = string.Join(", ", faltando.Take(5));
        var extra = faltando.Count > 5 ? $" (+{faltando.Count - 5})" : "";
        return $"itens críticos ausentes: {amostra}{extra}";
    }

    private static Dictionary<string, int> Contar(string texto)
    {
        var contagem = new Dictionary<string, int>(StringComparer.Ordinal);

        void Somar(string chave) =>
            contagem[chave] = contagem.TryGetValue(chave, out var n) ? n + 1 : 1;

        foreach (var padrao in Padroes)
            foreach (Match m in padrao.Matches(texto))
                Somar(m.Value);

        // Números: ignora separadores, porque 1.000 (en) vira 1,000 ou 1.000 (pt) conforme o idioma.
        foreach (Match m in Numeros.Matches(texto))
            Somar("#" + m.Value.Replace(".", "").Replace(",", ""));

        return contagem;
    }
}
