using System;

namespace Fisio_Solutions_API.Models
{
    public static class CategoriasErgonomia
    {
        public const string Escritorio = "Escritório";
        public const string TrabalhoPesado = "Trabalho Pesado";

        public const string ImagemEscritorio = "ergonomia_escritorio";
        public const string ImagemTrabalhoPesado = "ergonomia_trabalho_pesado";

        public static bool TryNormalizar(string? valor, out string categoriaNormalizada)
        {
            categoriaNormalizada = Escritorio;
            if (string.IsNullOrWhiteSpace(valor))
            {
                return false;
            }

            var norm = valor.Trim().ToLowerInvariant();

            if (norm == "escritório" ||
                norm == "escritorio" ||
                norm == "ergonomia_escritorio")
            {
                categoriaNormalizada = Escritorio;
                return true;
            }

            if (norm == "trabalho pesado" ||
                norm == "trabalho_pesado" ||
                norm == "trabalhopesado" ||
                norm == "pesado" ||
                norm == "ergonomia_trabalho_pesado")
            {
                categoriaNormalizada = TrabalhoPesado;
                return true;
            }

            return false;
        }

        public static string NormalizarOuPadrao(string? categoria, string? imagemUrl = null)
        {
            if (TryNormalizar(categoria, out var normalizada))
            {
                return normalizada;
            }

            if (TryNormalizar(imagemUrl, out var porImagem))
            {
                return porImagem;
            }

            return Escritorio;
        }

        public static string ObterImagemPorCategoria(string? categoria)
        {
            var normalizada = NormalizarOuPadrao(categoria);
            return normalizada == TrabalhoPesado
                ? ImagemTrabalhoPesado
                : ImagemEscritorio;
        }
    }

    public class DicaErgonomia
    {
        public int Id { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string Categoria { get; set; } = CategoriasErgonomia.Escritorio; // "Escritório", "Trabalho Pesado"
        public string Conteudo { get; set; } = string.Empty;
        public string? ImagemIlustracaoUrl { get; set; } = CategoriasErgonomia.ImagemEscritorio;
        public bool Ativo { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
