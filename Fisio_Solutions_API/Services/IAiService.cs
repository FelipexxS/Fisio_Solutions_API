using Fisio_Solutions_API.DTOs;

namespace Fisio_Solutions_API.Services
{
    public class RecomendacaoIaResult
    {
        public int ExercicioId { get; set; }
        public string MotivoRecomendacao { get; set; } = string.Empty;
    }

    public interface IAiService
    {
        /// <summary>
        /// Analisa a queixa em linguagem natural do usuário e retorna os exercícios mais adequados do catálogo.
        /// </summary>
        Task<List<RecomendacaoIaResult>> RecomendarExerciciosPorQueixaAsync(
            string queixa,
            List<ExercicioDto> catalogoExercicios);

        /// <summary>
        /// Constrói a seleção de exercícios ideais para a playlist inicial do usuário com base em sua profissão.
        /// </summary>
        Task<List<RecomendacaoIaResult>> RecomendarExerciciosPorProfissaoAsync(
            string profissao,
            List<ExercicioDto> catalogoExercicios);

        /// <summary>
        /// Gera uma nova dica de ergonomia personalizada para a profissão do usuário,
        /// classificando-a nas categorias "Escritório" ou "Trabalho Pesado" e evitando repetir dicas existentes.
        /// </summary>
        Task<CriarDicaErgonomiaDto> GerarDicaErgonomiaPorProfissaoAsync(
            string profissao,
            List<string> titulosExistentes,
            string? categoriaPreferida = null);
    }
}

