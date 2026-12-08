using Microsoft.EntityFrameworkCore;
using Fisio_Solutions_API.Data;
using Fisio_Solutions_API.DTOs;

namespace Fisio_Solutions_API.Services
{
    /// <summary>
    /// ConcreteDecorator B (GoF Decorator): Enriquece os DTOs de exercícios indicando
    /// se cada exercício está salvo em alguma playlist personalizada do usuário (IsSaved e PlaylistIds).
    /// </summary>
    public class UserSavedExercicioDecorator : ExercicioServiceDecorator
    {
        private readonly AppDbContext _context;

        public UserSavedExercicioDecorator(IExercicioService inner, AppDbContext context)
            : base(inner)
        {
            _context = context;
        }

        public override async Task<List<ExercicioDto>> GetAllAsync(string? regiaoCorpo, int? usuarioId)
        {
            var exercicios = await base.GetAllAsync(regiaoCorpo, usuarioId);

            if (!usuarioId.HasValue || exercicios.Count == 0)
            {
                return exercicios;
            }

            var userPlaylists = await _context.ListasExercicios
                .Include(l => l.Itens)
                .Where(l => l.UsuarioId == usuarioId.Value)
                .ToListAsync();

            var exerciseToPlaylistIds = new Dictionary<int, List<int>>();
            foreach (var playlist in userPlaylists)
            {
                foreach (var item in playlist.Itens)
                {
                    if (!exerciseToPlaylistIds.TryGetValue(item.ExercicioId, out var listIds))
                    {
                        listIds = new List<int>();
                        exerciseToPlaylistIds[item.ExercicioId] = listIds;
                    }
                    if (!listIds.Contains(playlist.Id))
                    {
                        listIds.Add(playlist.Id);
                    }
                }
            }

            foreach (var exercicio in exercicios)
            {
                if (exerciseToPlaylistIds.TryGetValue(exercicio.Id, out var playlistIds))
                {
                    exercicio.IsSaved = playlistIds.Count > 0;
                    exercicio.PlaylistIds = playlistIds;
                }
                else
                {
                    exercicio.IsSaved = false;
                    exercicio.PlaylistIds = new List<int>();
                }
            }

            return exercicios;
        }

        public override async Task<ExercicioDto?> GetByIdAsync(int id, int? usuarioId)
        {
            var exercicio = await base.GetByIdAsync(id, usuarioId);

            if (exercicio == null || !usuarioId.HasValue)
            {
                return exercicio;
            }

            var playlistIds = await _context.ListasExercicios
                .Where(l => l.UsuarioId == usuarioId.Value && l.Itens.Any(i => i.ExercicioId == id))
                .Select(l => l.Id)
                .ToListAsync();

            exercicio.IsSaved = playlistIds.Count > 0;
            exercicio.PlaylistIds = playlistIds;

            return exercicio;
        }
    }
}

