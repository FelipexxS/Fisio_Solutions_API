using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Fisio_Solutions_API.Data;
using Fisio_Solutions_API.DTOs;
using Fisio_Solutions_API.Models;
using Fisio_Solutions_API.Services;

namespace Fisio_Solutions_API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ExerciciosController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IExercicioService _exercicioService;
        private readonly IAiService _aiService;

        public ExerciciosController(
            AppDbContext context,
            IExercicioService exercicioService,
            IAiService aiService)
        {
            _context = context;
            _exercicioService = exercicioService;
            _aiService = aiService;
        }

        /// <summary>
        /// Lista todos os exercícios ativos, com filtro opcional por região do corpo e indicador se está salvo pelo usuário.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? regiaoCorpo, [FromQuery] int? usuarioId)
        {
            var userId = usuarioId ?? GetUserIdFromClaims();
            var dtos = await _exercicioService.GetAllAsync(regiaoCorpo, userId);
            return Ok(dtos);
        }

        /// <summary>
        /// Busca semântica / Recomendação de exercícios por linguagem natural via IA.
        /// Exemplo: GET /api/exercicios/recomendar?queixa=estou com formigamento ao digitar&usuarioId=1
        /// </summary>
        [HttpGet("recomendar")]
        public async Task<IActionResult> RecomendarPorQueixa([FromQuery] string? queixa, [FromQuery] int? usuarioId)
        {
            if (string.IsNullOrWhiteSpace(queixa))
            {
                return BadRequest(new { message = "Informe o parâmetro 'queixa' para receber recomendações de exercícios." });
            }

            var userId = usuarioId ?? GetUserIdFromClaims();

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
                        PlaylistIds = exercicio.PlaylistIds,
                        MotivoRecomendacao = rec.MotivoRecomendacao
                    });
                }
            }

            return Ok(resultado);
        }

        /// <summary>
        /// Obtém detalhes de um exercício específico por ID.
        /// </summary>
        [HttpGet("{id:int}")]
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

        /// <summary>
        /// Cadastra um novo exercício no catálogo (Exclusivo Admin).
        /// POST /api/exercicios
        /// </summary>
        [Authorize(Roles = UserRoles.Admin)]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CriarExercicioDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var regiao = NormalizarRegiaoCorpo(request.RegiaoCorpo);
            var objetivo = string.IsNullOrWhiteSpace(request.Objetivo)
                ? "alongamento"
                : request.Objetivo.Trim().ToLowerInvariant();

            var imagemFinal = string.IsNullOrWhiteSpace(request.ImagemIlustracaoUrl)
                ? ObterPlaceholderPorRegiao(regiao)
                : request.ImagemIlustracaoUrl.Trim();

            var novoExercicio = new Exercicio
            {
                Titulo = request.Titulo.Trim(),
                RegiaoCorpo = regiao,
                Objetivo = objetivo,
                DescricaoPassoAPasso = request.DescricaoPassoAPasso.Trim(),
                ImagemIlustracaoUrl = imagemFinal,
                VideoUrl = string.IsNullOrWhiteSpace(request.VideoUrl) ? null : request.VideoUrl.Trim(),
                RepeticaoSugerida = string.IsNullOrWhiteSpace(request.RepeticaoSugerida)
                    ? "10 a 12 repetições"
                    : request.RepeticaoSugerida.Trim(),
                DuracaoSegundos = request.DuracaoSegundos > 0 ? request.DuracaoSegundos : 30,
                Ativo = true
            };

            _context.Exercicios.Add(novoExercicio);
            await _context.SaveChangesAsync();

            _exercicioService.InvalidateCache();

            return CreatedAtAction(nameof(GetById), new { id = novoExercicio.Id }, MapToDto(novoExercicio));
        }

        /// <summary>
        /// Atualiza um exercício existente no catálogo (Exclusivo Admin).
        /// PUT /api/exercicios/{id}
        /// </summary>
        [Authorize(Roles = UserRoles.Admin)]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] AtualizarExercicioDto request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var exercicio = await _context.Exercicios.FindAsync(id);
            if (exercicio == null)
            {
                return NotFound(new { message = "Exercício não encontrado para atualização." });
            }

            var regiao = NormalizarRegiaoCorpo(request.RegiaoCorpo);

            exercicio.Titulo = request.Titulo.Trim();
            exercicio.RegiaoCorpo = regiao;
            exercicio.Objetivo = string.IsNullOrWhiteSpace(request.Objetivo)
                ? "alongamento"
                : request.Objetivo.Trim().ToLowerInvariant();
            exercicio.DescricaoPassoAPasso = request.DescricaoPassoAPasso.Trim();
            exercicio.ImagemIlustracaoUrl = string.IsNullOrWhiteSpace(request.ImagemIlustracaoUrl)
                ? ObterPlaceholderPorRegiao(regiao)
                : request.ImagemIlustracaoUrl.Trim();
            exercicio.VideoUrl = string.IsNullOrWhiteSpace(request.VideoUrl) ? null : request.VideoUrl.Trim();
            exercicio.RepeticaoSugerida = string.IsNullOrWhiteSpace(request.RepeticaoSugerida)
                ? "10 a 12 repetições"
                : request.RepeticaoSugerida.Trim();
            exercicio.DuracaoSegundos = request.DuracaoSegundos > 0 ? request.DuracaoSegundos : 30;
            exercicio.Ativo = request.Ativo;

            await _context.SaveChangesAsync();
            _exercicioService.InvalidateCache();

            return Ok(MapToDto(exercicio));
        }

        /// <summary>
        /// Remove (ou inativa caso esteja referenciado em playlists) um exercício do catálogo (Exclusivo Admin).
        /// DELETE /api/exercicios/{id}
        /// </summary>
        [Authorize(Roles = UserRoles.Admin)]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var exercicio = await _context.Exercicios.FindAsync(id);
            if (exercicio == null)
            {
                return NotFound(new { message = "Exercício não encontrado para exclusão." });
            }

            var possuiVinculoPlaylist = await _context.ListaExercicioItens.AnyAsync(i => i.ExercicioId == id);
            if (possuiVinculoPlaylist)
            {
                exercicio.Ativo = false;
            }
            else
            {
                _context.Exercicios.Remove(exercicio);
            }

            await _context.SaveChangesAsync();
            _exercicioService.InvalidateCache();

            return Ok(new
            {
                message = "Exercício removido com sucesso.",
                id = id
            });
        }

        private static string NormalizarRegiaoCorpo(string regiao)
        {
            var norm = regiao.Trim().ToLowerInvariant();
            if (norm.Contains("coluna")) return "Coluna";
            if (norm.Contains("pesco")) return "Pescoço";
            if (norm.Contains("braco") || norm.Contains("braço")) return "Braços";
            if (norm.Contains("perna")) return "Pernas";
            return regiao.Trim();
        }

        private static string ObterPlaceholderPorRegiao(string regiao)
        {
            return regiao switch
            {
                "Pescoço" => "pescoco_placeholder",
                "Braços" => "bracos_placeholder",
                "Pernas" => "pernas_placeholder",
                _ => "coluna_placeholder"
            };
        }

        private static ExercicioDto MapToDto(Exercicio e)
        {
            return new ExercicioDto
            {
                Id = e.Id,
                Titulo = e.Titulo,
                RegiaoCorpo = e.RegiaoCorpo,
                Objetivo = e.Objetivo,
                DescricaoPassoAPasso = e.DescricaoPassoAPasso,
                ImagemIlustracaoUrl = e.ImagemIlustracaoUrl,
                VideoUrl = e.VideoUrl,
                RepeticaoSugerida = e.RepeticaoSugerida,
                DuracaoSegundos = e.DuracaoSegundos,
                Ativo = e.Ativo,
                IsSaved = false
            };
        }

        private int? GetUserIdFromClaims()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;

            return int.TryParse(claim, out var id) ? id : null;
        }
    }
}
