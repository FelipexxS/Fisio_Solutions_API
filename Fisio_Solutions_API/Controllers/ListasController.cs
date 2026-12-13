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
    [Route("api/playlists")]
    public class ListasController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IListaExerciciosCaretaker _caretaker;

        public ListasController(AppDbContext context, IListaExerciciosCaretaker caretaker)
        {
            _context = context;
            _caretaker = caretaker;
        }

        /// <summary>
        /// Lista todas as playlists de exercícios do usuário (0 ou muitas).
        /// GET /api/listas?usuarioId=1
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetPlaylists([FromQuery] int? usuarioId)
        {
            var userId = await ResolveUserIdAsync(usuarioId);
            if (!userId.HasValue)
            {
                return Ok(new List<ListaUsuarioDto>());
            }

            var playlists = await _context.ListasExercicios
                .Include(l => l.Itens)
                    .ThenInclude(i => i.Exercicio)
                .Where(l => l.UsuarioId == userId.Value)
                .OrderBy(l => l.Id)
                .ToListAsync();

            var dtos = playlists.Select(MapPlaylistToDto).ToList();
            return Ok(dtos);
        }

        /// <summary>
        /// Obtém os detalhes e exercícios de uma playlist específica.
        /// GET /api/listas/{playlistId}
        /// </summary>
        [HttpGet("{playlistId:int}")]
        public async Task<IActionResult> GetPlaylistById(int playlistId, [FromQuery] int? usuarioId)
        {
            var playlist = await _context.ListasExercicios
                .Include(l => l.Itens)
                    .ThenInclude(i => i.Exercicio)
                .FirstOrDefaultAsync(l => l.Id == playlistId);

            if (playlist == null)
            {
                return NotFound(new { message = "Playlist não encontrada." });
            }

            var userId = usuarioId ?? GetUserIdFromClaims();
            if (userId.HasValue && playlist.UsuarioId != userId.Value)
            {
                return Forbid();
            }

            return Ok(MapPlaylistToDto(playlist));
        }

        /// <summary>
        /// Cria uma nova playlist de exercícios para o usuário (podendo opcionalmente já salvar um exercício inicial).
        /// POST /api/listas/playlist
        /// </summary>
        [HttpPost("playlist")]
        [HttpPost("criar")]
        public async Task<IActionResult> CriarPlaylist([FromBody] CriarPlaylistRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userId = await ResolveOrCreateDemoUserIdAsync(request.UsuarioId);

            var novaPlaylist = new ListaExercicios
            {
                UsuarioId = userId,
                NomeLista = request.NomeLista.Trim(),
                Categoria = string.IsNullOrWhiteSpace(request.Categoria) ? null : request.Categoria.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            _context.ListasExercicios.Add(novaPlaylist);
            await _context.SaveChangesAsync();

            if (request.ExercicioInicialId.HasValue && request.ExercicioInicialId.Value > 0)
            {
                var exercicio = await _context.Exercicios.FindAsync(request.ExercicioInicialId.Value);
                if (exercicio != null && exercicio.Ativo)
                {
                    var itemInicial = new ListaExercicioItem
                    {
                        ListaId = novaPlaylist.Id,
                        ExercicioId = exercicio.Id,
                        OrdemPosicao = 1
                    };
                    _context.ListaExercicioItens.Add(itemInicial);
                    await _context.SaveChangesAsync();
                }
            }

            var recarregada = await _context.ListasExercicios
                .Include(l => l.Itens)
                    .ThenInclude(i => i.Exercicio)
                .FirstAsync(l => l.Id == novaPlaylist.Id);

            return CreatedAtAction(
                nameof(GetPlaylistById),
                new { playlistId = novaPlaylist.Id, usuarioId = userId },
                MapPlaylistToDto(recarregada));
        }

        /// <summary>
        /// Edita os dados (nome/categoria) de uma playlist existente.
        /// PUT /api/listas/{playlistId}
        /// </summary>
        [HttpPut("{playlistId:int}")]
        public async Task<IActionResult> AtualizarPlaylist(
            int playlistId,
            [FromBody] AtualizarPlaylistRequest request,
            [FromQuery] int? usuarioId)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var playlist = await _context.ListasExercicios
                .Include(l => l.Itens)
                    .ThenInclude(i => i.Exercicio)
                .FirstOrDefaultAsync(l => l.Id == playlistId);

            if (playlist == null)
            {
                return NotFound(new { message = "Playlist não encontrada." });
            }

            var userId = usuarioId ?? GetUserIdFromClaims();
            if (userId.HasValue && playlist.UsuarioId != userId.Value)
            {
                return Forbid();
            }

            _caretaker.SaveState(playlist.UsuarioId, playlist.Id, playlist.SaveToMemento());

            playlist.NomeLista = request.NomeLista.Trim();
            if (request.Categoria != null)
            {
                playlist.Categoria = string.IsNullOrWhiteSpace(request.Categoria) ? null : request.Categoria.Trim();
            }

            await _context.SaveChangesAsync();

            return Ok(MapPlaylistToDto(playlist));
        }

        /// <summary>
        /// Exclui uma playlist do usuário (e remove seus itens em cascata).
        /// DELETE /api/listas/{playlistId}
        /// </summary>
        [HttpDelete("{playlistId:int}")]
        public async Task<IActionResult> DeletarPlaylist(int playlistId, [FromQuery] int? usuarioId)
        {
            var playlist = await _context.ListasExercicios.FindAsync(playlistId);
            if (playlist == null)
            {
                return NotFound(new { message = "Playlist não encontrada." });
            }

            var userId = usuarioId ?? GetUserIdFromClaims();
            if (userId.HasValue && playlist.UsuarioId != userId.Value)
            {
                return Forbid();
            }

            _context.ListasExercicios.Remove(playlist);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Playlist excluída com sucesso.",
                playlistId = playlistId
            });
        }

        /// <summary>
        /// Adiciona um exercício a uma playlist específica escolhida pelo usuário (via rota).
        /// POST /api/listas/{playlistId}/itens
        /// </summary>
        [HttpPost("{playlistId:int}/itens")]
        public async Task<IActionResult> AdicionarExercicioNaPlaylist(
            int playlistId,
            [FromBody] AdicionarItemListaRequest request)
        {
            request.PlaylistId = playlistId;
            return await AdicionarExercicio(request);
        }

        /// <summary>
        /// Endpoint POST /api/listas para associar um exercício a uma playlist específica (requer PlaylistId).
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AdicionarExercicio([FromBody] AdicionarItemListaRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            if (!request.PlaylistId.HasValue || request.PlaylistId.Value <= 0)
            {
                return BadRequest(new { message = "É obrigatório informar o 'playlistId' para salvar o exercício." });
            }

            var exercicio = await _context.Exercicios.FindAsync(request.ExercicioId);
            if (exercicio == null || !exercicio.Ativo)
            {
                return NotFound(new { message = "Exercício não encontrado." });
            }

            var playlist = await _context.ListasExercicios
                .Include(l => l.Itens)
                .FirstOrDefaultAsync(l => l.Id == request.PlaylistId.Value);

            if (playlist == null)
            {
                return NotFound(new { message = "Playlist selecionada não encontrada." });
            }

            var userId = request.UsuarioId ?? GetUserIdFromClaims();
            if (userId.HasValue && playlist.UsuarioId != userId.Value)
            {
                return Forbid();
            }

            var itemExistente = playlist.Itens.FirstOrDefault(i => i.ExercicioId == request.ExercicioId);
            if (itemExistente != null)
            {
                return Ok(new
                {
                    message = "Exercício já está salvo nesta playlist.",
                    playlistId = playlist.Id,
                    exercicioId = request.ExercicioId,
                    totalSalvos = playlist.Itens.Count
                });
            }

            _caretaker.SaveState(playlist.UsuarioId, playlist.Id, playlist.SaveToMemento());

            var proximaPosicao = playlist.Itens.Count == 0
                ? 1
                : playlist.Itens.Max(i => i.OrdemPosicao) + 1;

            var novoItem = new ListaExercicioItem
            {
                ListaId = playlist.Id,
                ExercicioId = request.ExercicioId,
                OrdemPosicao = proximaPosicao
            };

            _context.ListaExercicioItens.Add(novoItem);
            await _context.SaveChangesAsync();

            var totalSalvos = await _context.ListaExercicioItens.CountAsync(i => i.ListaId == playlist.Id);

            return CreatedAtAction(
                nameof(GetPlaylistById),
                new { playlistId = playlist.Id, usuarioId = playlist.UsuarioId },
                new
                {
                    message = "Exercício adicionado à playlist com sucesso.",
                    playlistId = playlist.Id,
                    exercicioId = request.ExercicioId,
                    totalSalvos = totalSalvos
                });
        }

        /// <summary>
        /// Remove um exercício de uma playlist específica do usuário.
        /// DELETE /api/listas/{playlistId}/itens/{exercicioId}
        /// </summary>
        [HttpDelete("{playlistId:int}/itens/{exercicioId:int}")]
        public async Task<IActionResult> RemoverExercicioDaPlaylist(
            int playlistId,
            int exercicioId,
            [FromQuery] int? usuarioId)
        {
            var playlist = await _context.ListasExercicios
                .Include(l => l.Itens)
                .FirstOrDefaultAsync(l => l.Id == playlistId);

            if (playlist == null)
            {
                return NotFound(new { message = "Playlist não encontrada." });
            }

            var userId = usuarioId ?? GetUserIdFromClaims();
            if (userId.HasValue && playlist.UsuarioId != userId.Value)
            {
                return Forbid();
            }

            var item = playlist.Itens.FirstOrDefault(i => i.ExercicioId == exercicioId);
            if (item == null)
            {
                return NotFound(new { message = "Exercício não encontrado nesta playlist." });
            }

            _caretaker.SaveState(playlist.UsuarioId, playlist.Id, playlist.SaveToMemento());

            _context.ListaExercicioItens.Remove(item);
            await _context.SaveChangesAsync();

            // Reordena as posições restantes sequencialmente
            var restantes = await _context.ListaExercicioItens
                .Where(i => i.ListaId == playlist.Id)
                .OrderBy(i => i.OrdemPosicao)
                .ToListAsync();

            for (var idx = 0; idx < restantes.Count; idx++)
            {
                restantes[idx].OrdemPosicao = idx + 1;
            }

            if (restantes.Count > 0)
            {
                await _context.SaveChangesAsync();
            }

            return Ok(new
            {
                message = "Exercício removido da playlist com sucesso.",
                playlistId = playlist.Id,
                exercicioId = exercicioId,
                totalRestantes = restantes.Count
            });
        }

        /// <summary>
        /// Desfaz a última alteração realizada em uma playlist específica utilizando o padrão Memento (GoF).
        /// POST /api/listas/{playlistId}/undo
        /// </summary>
        [HttpPost("{playlistId:int}/undo")]
        public async Task<IActionResult> DesfazerUltimaAlteracao(int playlistId, [FromQuery] int? usuarioId)
        {
            var playlist = await _context.ListasExercicios
                .Include(l => l.Itens)
                .FirstOrDefaultAsync(l => l.Id == playlistId);

            if (playlist == null)
            {
                return NotFound(new { message = "Playlist não encontrada." });
            }

            var userId = usuarioId ?? GetUserIdFromClaims();
            if (userId.HasValue && playlist.UsuarioId != userId.Value)
            {
                return Forbid();
            }

            var memento = _caretaker.PopState(playlist.UsuarioId, playlist.Id);
            if (memento == null)
            {
                return BadRequest(new { message = "Não há alterações anteriores para desfazer nesta playlist." });
            }

            playlist.RestoreFromMemento(memento);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Última alteração desfeita com sucesso.",
                playlistId = playlist.Id,
                nomeLista = playlist.NomeLista,
                totalSalvos = playlist.Itens.Count,
                restoredSnapshotFrom = memento.SavedAt
            });
        }

        private static ListaUsuarioDto MapPlaylistToDto(ListaExercicios lista)
        {
            var itensOrdenados = lista.Itens
                .OrderBy(i => i.OrdemPosicao)
                .Where(i => i.Exercicio != null && i.Exercicio.Ativo)
                .Select(i => new ExercicioDto
                {
                    Id = i.Exercicio!.Id,
                    Titulo = i.Exercicio.Titulo,
                    RegiaoCorpo = i.Exercicio.RegiaoCorpo,
                    Objetivo = i.Exercicio.Objetivo,
                    DescricaoPassoAPasso = i.Exercicio.DescricaoPassoAPasso,
                    ImagemIlustracaoUrl = i.Exercicio.ImagemIlustracaoUrl,
                    VideoUrl = i.Exercicio.VideoUrl,
                    RepeticaoSugerida = i.Exercicio.RepeticaoSugerida,
                    DuracaoSegundos = i.Exercicio.DuracaoSegundos,
                    Ativo = i.Exercicio.Ativo,
                    IsSaved = true,
                    OrdemPosicao = i.OrdemPosicao,
                    PlaylistIds = new List<int> { lista.Id }
                }).ToList();

            return new ListaUsuarioDto
            {
                Id = lista.Id,
                UsuarioId = lista.UsuarioId,
                NomeLista = lista.NomeLista,
                Categoria = lista.Categoria,
                CreatedAt = lista.CreatedAt,
                TotalExercicios = itensOrdenados.Count,
                Exercicios = itensOrdenados
            };
        }

        private async Task<int?> ResolveUserIdAsync(int? queryUserId)
        {
            var userId = queryUserId ?? GetUserIdFromClaims();
            if (userId.HasValue)
            {
                return userId.Value;
            }

            var firstClient = await _context.Users
                .FirstOrDefaultAsync(u => u.Role == UserRoles.Cliente);
            return firstClient?.Id;
        }

        private async Task<int> ResolveOrCreateDemoUserIdAsync(int? requestUserId)
        {
            var userId = requestUserId ?? GetUserIdFromClaims();
            if (userId.HasValue)
            {
                return userId.Value;
            }

            var firstClient = await _context.Users
                .FirstOrDefaultAsync(u => u.Role == UserRoles.Cliente);

            if (firstClient == null)
            {
                firstClient = new User
                {
                    FullName = "Paciente Demonstração",
                    Email = "paciente@fisiosolutions.com",
                    Profession = "Paciente",
                    Role = UserRoles.Cliente,
                    BirthDate = "01/01/1990",
                    PasswordHash = "demo",
                    PasswordSalt = "demo"
                };
                _context.Users.Add(firstClient);
                await _context.SaveChangesAsync();
            }

            return firstClient.Id;
        }

        private int? GetUserIdFromClaims()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;

            return int.TryParse(claim, out var id) ? id : null;
        }
    }
}
