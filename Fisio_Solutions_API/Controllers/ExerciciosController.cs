using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Fisio_Solutions_API.DTOs;
using Fisio_Solutions_API.Services;

namespace Fisio_Solutions_API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ExerciciosController : ControllerBase
    {
        private readonly IExercicioService _exercicioService;
        private readonly IAiService _aiService;

        public ExerciciosController(IExercicioService exercicioService, IAiService aiService)
        {
            _exercicioService = exercicioService;
            _aiService = aiService;
        }

        /// <summary>
        /// Lista todos os exercícios ativos, com filtro opcional por região do corpo e indicador se está salvo pelo usuário.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? regiaoCorpo, [FromQuery] int? usuarioId)
        {
            // Identifica usuário pelo token ou query param
            var userId = usuarioId ?? GetUserIdFromClaims();

            var dtos = await _exercicioService.GetAllAsync(regiaoCorpo, userId);

            return Ok(dtos);
        }

        /// <summary>
        /// Busca semântica / Recomendação de exercícios por linguagem natural via IA.
        /// Exemplo: GET /api/exercicios/recomendar?queixa=estou com formigamento ao digitar&usuarioId=1
        /// Aproveita a cadeia de Decorators (Cache + IsSaved do usuário).
        /// </summary>
        [HttpGet("recomendar")]
        public async Task<IActionResult> RecomendarPorQueixa([FromQuery] string? queixa, [FromQuery] int? usuarioId)
        {
            if (string.IsNullOrWhiteSpace(queixa))
            {
                return BadRequest(new { message = "Informe o parâmetro 'queixa' para receber recomendações de exercícios." });
            }

            var userId = usuarioId ?? GetUserIdFromClaims();

            // Obtém o catálogo passando pelos Decorators (Cache + indicador IsSaved para o usuário)
            var catalogoCompleto = await _exercicioService.GetAllAsync(null, userId);

            var recomendacoesIa = await _aiService.RecomendarExerciciosPorQueixaAsync(queixa.Trim(), catalogoCompleto);

            var mapaCatalogo = catalogoCompleto.ToDictionary(e => e.Id);
            var resultado = new List<ExercicioRecomendadoDto>();

            foreach (var rec in recomendacoesIa)
            {
                if (mapaCatalogo.TryGetValue(rec.ExercicioId, out var exercicio))
                {
                    resultado.Add(new ExercicioRecomendadoDto
                    {
                        Id = exercicio.Id,
                        Titulo = exercicio.Titulo,
                        RegiaoCorpo = exercicio.RegiaoCorpo,
                        Objetivo = exercicio.Objetivo,
                        DescricaoPassoAPasso = exercicio.DescricaoPassoAPasso,
                        ImagemIlustracaoUrl = exercicio.ImagemIlustracaoUrl,
                        VideoUrl = exercicio.VideoUrl,
                        RepeticaoSugerida = exercicio.RepeticaoSugerida,
                        DuracaoSegundos = exercicio.DuracaoSegundos,
                        Ativo = exercicio.Ativo,
                        IsSaved = exercicio.IsSaved,
                        OrdemPosicao = exercicio.OrdemPosicao,
                        MotivoRecomendacao = rec.MotivoRecomendacao
                    });
                }
            }

            return Ok(resultado);
        }

        /// <summary>
        /// Obtém detalhes de um exercício específico por ID.
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id, [FromQuery] int? usuarioId)
        {
            var userId = usuarioId ?? GetUserIdFromClaims();

            var exercicio = await _exercicioService.GetByIdAsync(id, userId);
            if (exercicio == null)
            {
                return NotFound(new { message = "Exercício não encontrado." });
            }

            return Ok(exercicio);
        }

        private int? GetUserIdFromClaims()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;

            return int.TryParse(claim, out var id) ? id : null;
        }
    }
}

