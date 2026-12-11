using System.Text;

namespace TradutorTxt;

/// <summary>
/// Quebra um texto grande em blocos. Prefere cortar em linha em branco (limite de seção/parágrafo),
/// depois em fim de linha e, só se uma linha sozinha passar do limite, em fim de frase.
/// </summary>
public static class Divisor
{
    public static List<string> Dividir(string texto, int maximo)
    {
        var blocos = new List<string>();
        var buffer = new List<string>();
        var tamanho = 0;

        void Emitir(int quantas)
        {
            blocos.Add(string.Concat(buffer.Take(quantas)));
            buffer.RemoveRange(0, quantas);
            tamanho = buffer.Sum(l => l.Length);
        }

        foreach (var linha in SepararLinhas(texto))
        {
            if (linha.Length > maximo)
            {
                if (buffer.Count > 0)
                    Emitir(buffer.Count);
                blocos.AddRange(QuebrarLinhaLonga(linha, maximo));
                continue;
            }

            while (buffer.Count > 0 && tamanho + linha.Length > maximo)
                Emitir(PontoDeCorte(buffer, tamanho));

            buffer.Add(linha);
            tamanho += linha.Length;
        }

        if (buffer.Count > 0)
            Emitir(buffer.Count);

        return blocos;
    }

    // Quantas linhas do buffer devem sair: até a última linha em branco (se der um bloco razoável), senão todas.
    private static int PontoDeCorte(List<string> buffer, int tamanhoTotal)
    {
        var acumulado = tamanhoTotal;
        for (var i = buffer.Count - 1; i > 0; i--)
        {
            acumulado -= buffer[i].Length;
            if (buffer[i - 1].Trim().Length == 0 && acumulado >= tamanhoTotal / 3)
                return i; // inclui a linha em branco (índice i - 1)
        }
        return buffer.Count;
    }

    // Devolve cada linha já com o seu '\n' (ou '\r\n') no final, para a junção ser exata.
    private static IEnumerable<string> SepararLinhas(string texto)
    {
        var inicio = 0;
        while (inicio < texto.Length)
        {
            var fim = texto.IndexOf('\n', inicio);
            if (fim < 0)
            {
                yield return texto[inicio..];
                yield break;
            }
            yield return texto[inicio..(fim + 1)];
            inicio = fim + 1;
        }
    }

    private static IEnumerable<string> QuebrarLinhaLonga(string linha, int maximo)
    {
        var restante = linha;
        while (restante.Length > maximo)
        {
            var janela = restante[..maximo];
            var corte = MelhorCorte(janela);
            yield return restante[..corte];
            restante = restante[corte..];
        }
        if (restante.Length > 0)
            yield return restante;
    }

    private static int MelhorCorte(string janela)
    {
        // Prefere o fim de uma frase; senão, o último espaço; senão, corta no limite.
        foreach (var marcador in new[] { ". ", "! ", "? ", "。", "; ", ", ", " " })
        {
            var pos = janela.LastIndexOf(marcador, StringComparison.Ordinal);
            if (pos > janela.Length / 2)
                return pos + marcador.Length;
        }
        return janela.Length;
    }
}
