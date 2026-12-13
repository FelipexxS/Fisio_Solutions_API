using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Fisio_Solutions_API.DTOs
{
    public class CriarPlaylistRequest
    {
        [Required(ErrorMessage = "O nome da playlist é obrigatório.")]
        [StringLength(150, ErrorMessage = "O nome da playlist deve ter no máximo 150 caracteres.")]
        public string NomeLista { get; set; } = string.Empty;

        [StringLength(50)]
        public string? Categoria { get; set; }

        public int? UsuarioId { get; set; }

        public int? ExercicioInicialId { get; set; }
    }

    public class AtualizarPlaylistRequest
    {
        [Required(ErrorMessage = "O nome da playlist é obrigatório.")]
        [StringLength(150, ErrorMessage = "O nome da playlist deve ter no máximo 150 caracteres.")]
        public string NomeLista { get; set; } = string.Empty;

        [StringLength(50)]
        public string? Categoria { get; set; }
    }

    public class AdicionarItemListaRequest
    {
        [Required]
        public int ExercicioId { get; set; }

        public int? PlaylistId { get; set; }
        public int? UsuarioId { get; set; }
        public string? NomeLista { get; set; }
        public string? Categoria { get; set; }
    }

    public class CriarExercicioDto
    {
        [Required(ErrorMessage = "O título do exercício é obrigatório.")]
        [StringLength(200)]
        public string Titulo { get; set; } = string.Empty;

        [Required(ErrorMessage = "A região do corpo é obrigatória.")]
        [StringLength(50)]
        public string RegiaoCorpo { get; set; } = string.Empty;

        [StringLength(50)]
        public string Objetivo { get; set; } = "alongamento";

        [Required(ErrorMessage = "A descrição passo a passo é obrigatória.")]
        public string DescricaoPassoAPasso { get; set; } = string.Empty;

        public string? ImagemIlustracaoUrl { get; set; }

        [StringLength(500)]
        public string? VideoUrl { get; set; }

        public string? RepeticaoSugerida { get; set; } = "10 a 12 repetições";

        [Range(5, 3600, ErrorMessage = "A duração deve estar entre 5 e 3600 segundos.")]
        public int DuracaoSegundos { get; set; } = 30;
    }

    public class AtualizarExercicioDto : CriarExercicioDto
    {
        public bool Ativo { get; set; } = true;
    }

    public class ExercicioDto
    {
        public int Id { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string RegiaoCorpo { get; set; } = string.Empty;
        public string Objetivo { get; set; } = string.Empty;
        public string DescricaoPassoAPasso { get; set; } = string.Empty;
        public string ImagemIlustracaoUrl { get; set; } = string.Empty;
        public string? VideoUrl { get; set; }
        public string RepeticaoSugerida { get; set; } = string.Empty;
        public int DuracaoSegundos { get; set; }
        public bool Ativo { get; set; }
        public bool IsSaved { get; set; }
        public int OrdemPosicao { get; set; }
        public List<int> PlaylistIds { get; set; } = new();
    }

    public class ExercicioRecomendadoDto : ExercicioDto
    {
        public string MotivoRecomendacao { get; set; } = string.Empty;
    }

    public class ListaUsuarioDto
    {
        public int Id { get; set; }
        public int UsuarioId { get; set; }
        public string NomeLista { get; set; } = string.Empty;
        public string? Categoria { get; set; }
        public DateTime CreatedAt { get; set; }
        public int TotalExercicios { get; set; }
        public List<ExercicioDto> Exercicios { get; set; } = new();
    }
}

