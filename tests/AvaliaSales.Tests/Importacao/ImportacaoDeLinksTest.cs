using System.Net;
using AvaliaSales.Api.Autenticacao;
using AvaliaSales.Application.Importacao;
using AvaliaSales.Domain.Placas;
using AvaliaSales.Tests.Apoio;
using Microsoft.Extensions.DependencyInjection;

namespace AvaliaSales.Tests.Importacao;

[Collection(ColecaoDaApi.Nome)]
public sealed class ImportacaoDeLinksTest(ApiDeTeste api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static LinhaDeLink Linha(int n, string codigo, string destino, bool ativo = true) =>
        new(n, codigo, "Avaliação no Google", destino, ativo, 21, DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddMonths(-3));

    private async Task<ResultadoDosLinks> Importar(Guid revendedorId, IReadOnlyList<LinhaDeLink> linhas, bool ensaio)
    {
        using var escopo = api.Fabrica.Services.CreateScope();
        escopo.ServiceProvider.GetRequiredService<AcessoDaRequisicao>().Assumir(revendedorId);
        return await escopo.ServiceProvider.GetRequiredService<Application.Importacao.Importacao>().ImportarLinks(linhas, ensaio, Ct);
    }

    [Fact]
    public async Task Link_importado_responde_no_mesmo_codigo_com_os_cliques_de_origem()
    {
        var (revendedorId, _) = await api.CriarRevendedor("Revenda dos Links Importados");
        var (ligado, desligado) = (CodigoDaPlaca.Sortear(), CodigoDaPlaca.Sortear());
        IReadOnlyList<LinhaDeLink> linhas = [
            Linha(2, ligado.ToLowerInvariant(), "https://g.page/r/importado/review"),
            Linha(3, desligado, "https://cardapio.exemplo.com.br/menu", ativo: false),
        ];

        var ensaio = await Importar(revendedorId, linhas, ensaio: true);
        Assert.Equal((false, 2, 1), (ensaio.Gravado, ensaio.Importados, ensaio.Inativos));
        await using (var banco = new BancoDeDadosDoDono(api.ConexaoDoDono))
        {
            Assert.Equal(0, await banco.Contar($"select count(*) from links where revendedor_id = '{revendedorId}'"));
        }

        var feito = await Importar(revendedorId, linhas, ensaio: false);
        Assert.True(feito.Gravado, string.Join("; ", feito.Recusas));

        var anonimo = api.Fabrica.CreateClient(new() { AllowAutoRedirect = false });
        anonimo.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Linux; Android 14)");
        var clique = await anonimo.GetAsync($"/l/{ligado}", Ct);
        Assert.Equal(HttpStatusCode.Found, clique.StatusCode);
        Assert.Equal("https://g.page/r/importado/review", clique.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync($"/l/{desligado}", Ct)).StatusCode);

        await using (var banco = new BancoDeDadosDoDono(api.ConexaoDoDono))
        {
            Assert.Equal(22, await banco.Contar($"select cliques from links where codigo = '{ligado}'"));
            Assert.Equal(2, await banco.Contar($"select count(*) from codigos_de_link where revendedor_id = '{revendedorId}'"));
        }

        // De novo, o arquivo passa sem duplicar.
        var outraVez = await Importar(revendedorId, linhas, ensaio: false);
        Assert.Equal((0, 2), (outraVez.Importados, outraVez.JaImportados));
    }

    [Fact]
    public async Task Codigo_de_outra_revenda_recusa_o_arquivo_inteiro()
    {
        var (primeira, _) = await api.CriarRevendedor("Revenda Dona do Código");
        var (segunda, _) = await api.CriarRevendedor("Revenda que Chegou Depois");
        var codigo = CodigoDaPlaca.Sortear();
        Assert.True((await Importar(primeira, [Linha(2, codigo, "https://primeira.exemplo.com.br")], ensaio: false)).Gravado);

        var livre = CodigoDaPlaca.Sortear();
        var recusado = await Importar(segunda, [Linha(2, livre, "https://segunda.exemplo.com.br"), Linha(3, codigo, "https://segunda.exemplo.com.br/b")], ensaio: false);

        Assert.False(recusado.Gravado);
        Assert.Contains(recusado.Recusas, r => r.StartsWith("Linha 3", StringComparison.Ordinal));
        await using var banco = new BancoDeDadosDoDono(api.ConexaoDoDono);
        Assert.Equal(0, await banco.Contar($"select count(*) from codigos_de_link where codigo = '{livre}'"));
    }

    [Fact]
    public async Task Cadeia_do_arquivo_entra_no_destino_final_e_o_link_repetido_continua_editavel()
    {
        var revenda = await api.RevendaComEstoque("Revenda da Cadeia de Links");
        var (final, cadeia, outro) = (CodigoDaPlaca.Sortear(), CodigoDaPlaca.Sortear(), CodigoDaPlaca.Sortear());
        var feito = await Importar(revenda.Id, [
            Linha(2, final, "https://g.page/r/final/review"),
            Linha(3, cadeia, $"https://sistema-anterior.exemplo.com.br/l/{final.ToLowerInvariant()}"),
            Linha(4, outro, "https://g.page/r/final/review"),
        ], ensaio: false);
        Assert.True(feito.Gravado, string.Join("; ", feito.Recusas));

        await using (var banco = new BancoDeDadosDoDono(api.ConexaoDoDono))
        {
            Assert.Equal("https://g.page/r/final/review", await banco.Texto($"select destino from links where codigo = '{cadeia}'"));
        }

        var importado = (await revenda.Dono.PegarItens("/links")).EnumerateArray().Single(l => l.GetProperty("codigo").GetString() == outro);
        await revenda.Dono.Colocar($"/links/{importado.GetProperty("id").GetGuid()}",
            new { titulo = "Novo título", destino = new { tipo = "Link", link = "https://g.page/r/final/review" } }, HttpStatusCode.OK);

        // Excluído depois, o código segue da revenda e o arquivo roda de novo.
        Assert.Equal(HttpStatusCode.NoContent, (await revenda.Dono.DeleteAsync($"/links/{importado.GetProperty("id").GetGuid()}", Ct)).StatusCode);
        var outraVez = await Importar(revenda.Id, [Linha(2, outro, "https://g.page/r/final/review")], ensaio: false);
        Assert.Equal((true, 0, 1), (outraVez.Gravado, outraVez.Importados, outraVez.JaImportados));
    }

    [Fact]
    public async Task Links_do_arquivo_em_laco_recusam_o_arquivo()
    {
        var (revendedorId, _) = await api.CriarRevendedor("Revenda do Laço de Links");
        var (a, b) = (CodigoDaPlaca.Sortear(), CodigoDaPlaca.Sortear());
        var recusado = await Importar(revendedorId, [
            Linha(2, a, $"https://antigo.exemplo.com.br/l/{b}"),
            Linha(3, b, $"https://antigo.exemplo.com.br/L/{a}"),
        ], ensaio: false);

        Assert.False(recusado.Gravado);
        Assert.Equal(2, recusado.Recusas.Count);
    }

    [Fact]
    public void Arquivo_le_ativo_cliques_e_datas()
    {
        var arquivo = Path.GetTempFileName();
        File.WriteAllText(arquivo, "codigo,titulo,destino,ativo,cliques,ultimo_clique_em,criado_em\n" +
            "Z7PP1D,\"Avaliação, Padaria\",https://g.page/r/x/review,1,21,2026-12-19T19:42:36Z,2026-09-28\n" +
            "PSDX8Q,,https://exemplo.com.br,0,2,,\n");
        try
        {
            var linhas = global::AvaliaSales.Api.Importar.LerLinks(arquivo);

            Assert.Equal(("Avaliação, Padaria", true, 21L), (linhas[0].Titulo, linhas[0].Ativo, linhas[0].Cliques));
            Assert.Equal(new DateTimeOffset(2026, 12, 19, 19, 42, 36, TimeSpan.Zero), linhas[0].UltimoCliqueEm);
            Assert.False(linhas[1].Ativo);
            Assert.Null(linhas[1].CriadoEm);
        }
        finally
        {
            File.Delete(arquivo);
        }
    }
}
