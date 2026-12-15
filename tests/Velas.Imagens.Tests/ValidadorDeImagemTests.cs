using System.Text;
using Velas.Imagens.Contratos;

namespace Velas.Imagens.Tests;

public class ValidadorDeImagemTests
{
    private static byte[] Arquivo(string nome) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Imagens", nome));

    [Theory]
    [InlineData("com-gps.jpg", FormatoDeImagem.Jpeg)]
    [InlineData("com-texto.png", FormatoDeImagem.Png)]
    [InlineData("com-gps.webp", FormatoDeImagem.WebP)]
    public void Aceita_foto_valida_e_remove_metadados(string nome, FormatoDeImagem formato)
    {
        var original = Arquivo(nome);
        Assert.True(Contem(original, "CameraFalsa"), "o arquivo de teste deveria ter EXIF");

        var (imagem, erro) = ValidadorDeImagem.Validar(original);

        Assert.Null(erro);
        Assert.NotNull(imagem);
        Assert.Equal(formato, imagem.Formato);
        Assert.Equal((320, 240), (imagem.Largura, imagem.Altura));
        Assert.False(Contem(imagem.Conteudo, "CameraFalsa"));
        Assert.False(Contem(imagem.Conteudo, "Exif"));
        Assert.False(Contem(imagem.Conteudo, "Secreta"));
        Assert.True(imagem.Conteudo.Length < original.Length);
    }

    [Theory]
    [InlineData("vetor.svg")]
    [InlineData("falsa.jpg")]
    [InlineData("cortada.jpg")]
    [InlineData("pequena.png")]
    [InlineData("bomba.png")]
    public void Recusa_arquivo_perigoso_ou_invalido(string nome)
    {
        var (imagem, erro) = ValidadorDeImagem.Validar(Arquivo(nome));

        Assert.Null(imagem);
        Assert.False(string.IsNullOrWhiteSpace(erro));
    }

    [Fact]
    public void Recusa_arquivo_grande_demais_e_vazio()
    {
        Assert.NotNull(ValidadorDeImagem.Validar(new byte[ValidadorDeImagem.TamanhoMaximoBytes + 1]).Erro);
        Assert.NotNull(ValidadorDeImagem.Validar([]).Erro);
    }

    [Fact]
    public void Lixo_aleatorio_nunca_derruba_o_validador()
    {
        var aleatorio = new Random(42);
        var jpeg = Arquivo("com-gps.jpg");
        for (var i = 0; i < 2000; i++)
        {
            var copia = (byte[])jpeg.Clone();
            for (var j = 0; j < 8; j++)
            {
                copia[aleatorio.Next(copia.Length)] = (byte)aleatorio.Next(256);
            }
            _ = ValidadorDeImagem.Validar(copia.AsSpan(0, aleatorio.Next(1, copia.Length)));
        }
    }

    private static bool Contem(byte[] dados, string texto) =>
        dados.AsSpan().IndexOf(Encoding.ASCII.GetBytes(texto)) >= 0;
}
