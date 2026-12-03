using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fisio_Solutions_API.DTOs;

namespace Fisio_Solutions_API.Services
{
    public class GeminiAiService : IAiService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<GeminiAiService> _logger;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public GeminiAiService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<GeminiAiService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<List<RecomendacaoIaResult>> RecomendarExerciciosPorQueixaAsync(
            string queixa,
            List<ExercicioDto> catalogoExercicios)
        {
            if (catalogoExercicios.Count == 0)
            {
                return new List<RecomendacaoIaResult>();
            }

            var apiKey = _configuration["Gemini:ApiKey"]
                      ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            var model = _configuration["Gemini:Model"] ?? "gemini-2.5-flash";

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                try
                {
                    var catalogoResumo = catalogoExercicios.Select(e => new
                    {
                        e.Id,
                        e.Titulo,
                        e.RegiaoCorpo,
                        e.Objetivo,
                        e.DescricaoPassoAPasso
                    });

                    var prompt = $@"Você é um assistente especialista em fisioterapia e ergonomia.
Analise a queixa ou necessidade informada pelo usuário e selecione de 1 a 4 exercícios do catálogo abaixo que melhor ajudam no alívio ou prevenção do problema relatado.

Queixa do usuário: ""{queixa}""

Catálogo de exercícios disponíveis (JSON):
{JsonSerializer.Serialize(catalogoResumo)}

Retorne APENAS um array JSON válido (sem blocos markdown) no seguinte formato exato:
[
  {{
    ""exercicioId"": 1,
    ""motivoRecomendacao"": ""Explicação curta e direta (1 frase) do porquê este exercício ajuda na queixa informada.""
  }}
]";

                    var responseText = await CallGeminiJsonAsync(apiKey, model, prompt);
                    if (!string.IsNullOrWhiteSpace(responseText))
                    {
                        var cleanedJson = CleanJsonBlock(responseText);
                        var recomendacoes = JsonSerializer.Deserialize<List<RecomendacaoIaResult>>(cleanedJson, JsonOptions);

                        if (recomendacoes != null && recomendacoes.Count > 0)
                        {
                            var validIds = catalogoExercicios.Select(e => e.Id).ToHashSet();
                            var filtradas = recomendacoes
                                .Where(r => validIds.Contains(r.ExercicioId))
                                .GroupBy(r => r.ExercicioId)
                                .Select(g => g.First())
                                .ToList();

                            if (filtradas.Count > 0)
                            {
                                return filtradas;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Falha ao consultar API do Gemini para recomendação de exercícios. Utilizando motor semântico local como fallback.");
                }
            }
            else
            {
                _logger.LogInformation("Chave Gemini:ApiKey não configurada. Utilizando motor semântico local para recomendar exercícios.");
            }

            return RecomendarLocalmenteFallback(queixa, catalogoExercicios);
        }

        public async Task<CriarDicaErgonomiaDto> GerarDicaErgonomiaPorProfissaoAsync(
            string profissao,
            List<string> titulosExistentes)
        {
            var profissaoLimpa = string.IsNullOrWhiteSpace(profissao)
                ? "Profissional"
                : profissao.Trim();

            var apiKey = _configuration["Gemini:ApiKey"]
                      ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            var model = _configuration["Gemini:Model"] ?? "gemini-2.5-flash";

            var imagensDisponiveis = new[]
            {
                "ergonomics_banner",
                "exercise_ilustration_1",
                "exercise_ilustration_2",
                "exercise_ilustration_3",
                "exercise_ilustration_4",
                "exercise_ilustration_5"
            };
            var imagemEscolhida = imagensDisponiveis[titulosExistentes.Count % imagensDisponiveis.Length];

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                try
                {
                    var listaEvitar = titulosExistentes.Count > 0
                        ? string.Join(", ", titulosExistentes.Select(t => $"\"{t}\""))
                        : "Nenhuma";

                    var prompt = $@"Você é um fisioterapeuta especialista em saúde ocupacional e ergonomia.
Crie uma nova dica diária de ergonomia altamente prática e personalizada para um usuário cuja profissão é: ""{profissaoLimpa}"".

Dicas já cadastradas (NÃO repita estes temas/títulos): {listaEvitar}

A dica deve seguir exatamente a estrutura das demais dicas do aplicativo:
- Um título claro e direto (máximo 120 caracteres) mencionando o hábito ergonômico ou a rotina de {profissaoLimpa}.
- Um conteúdo dividido em um parágrafo introdutório curto explicando o benefício, seguido de uma seção ""Orientações práticas:"" com 3 itens numerados (1., 2., 3.).

Retorne APENAS um objeto JSON válido (sem blocos markdown) no seguinte formato exato:
{{
  ""titulo"": ""Título da dica aqui"",
  ""conteudo"": ""Parágrafo introdutório...\n\nOrientações práticas:\n1. Primeira orientação.\n2. Segunda orientação.\n3. Terceira orientação."",
  ""imagemIlustracaoUrl"": ""{imagemEscolhida}""
}}";

                    var responseText = await CallGeminiJsonAsync(apiKey, model, prompt);
                    if (!string.IsNullOrWhiteSpace(responseText))
                    {
                        var cleanedJson = CleanJsonBlock(responseText);
                        var dicaGerada = JsonSerializer.Deserialize<CriarDicaErgonomiaDto>(cleanedJson, JsonOptions);
                        if (dicaGerada != null &&
                            !string.IsNullOrWhiteSpace(dicaGerada.Titulo) &&
                            !string.IsNullOrWhiteSpace(dicaGerada.Conteudo))
                        {
                            if (string.IsNullOrWhiteSpace(dicaGerada.ImagemIlustracaoUrl))
                            {
                                dicaGerada.ImagemIlustracaoUrl = imagemEscolhida;
                            }
                            return dicaGerada;
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Falha ao consultar API do Gemini para gerar dica de ergonomia. Utilizando gerador local por profissão.");
                }
            }
            else
            {
                _logger.LogInformation("Chave Gemini:ApiKey não configurada. Gerando dica de ergonomia personalizada localmente para a profissão '{Profissao}'.", profissaoLimpa);
            }

            return GerarDicaLocalPorProfissaoFallback(profissaoLimpa, titulosExistentes, imagemEscolhida);
        }

        private static CriarDicaErgonomiaDto GerarDicaLocalPorProfissaoFallback(
            string profissao,
            List<string> titulosExistentes,
            string imagemUrl)
        {
            var titulosSet = titulosExistentes
                .Select(t => RemoveDiacritics(t.ToLowerInvariant()))
                .ToHashSet();

            var candidatos = new List<(string Titulo, string Conteudo)>
            {
                (
                    $"Ergonomia Diária para {profissao}: Alinhamento Cervical e Lombar",
                    $"Na rotina de {profissao}, manter o alinhamento da coluna vertebral evita sobrecarga nos discos lombares e tensão acumulada nos ombros ao final do expediente.\n\nOrientações práticas:\n1. Apoie totalmente a região lombar no encosto da cadeira ou mantenha a pelve neutra durante suas atividades principais.\n2. Evite projetar a cabeça para a frente ao focar em telas ou documentos; mantenha o queixo paralelo ao chão.\n3. A cada 50 minutos de concentração contínua, faça 3 respirações profundas soltando o peso dos ombros."
                ),
                (
                    $"Prevenção de Sobrecarga nos Punhos e Ombros ({profissao})",
                    $"Movimentos repetitivos e posturas estáticas prolongadas na atuação como {profissao} exigem cuidado especial com as articulações dos membros superiores.\n\nOrientações práticas:\n1. Mantenha os cotovelos próximos ao tronco em um ângulo entre 90 e 100 graus para reduzir a tensão no músculo trapézio.\n2. Evite apoiar o peso dos braços diretamente sobre quinas rígidas da mesa ou bancada.\n3. Realize rotações suaves de punhos e abertura das mãos por 30 segundos entre tarefas longas."
                ),
                (
                    $"Organização do Espaço de Trabalho para {profissao}",
                    $"Organizar as ferramentas de uso frequente na rotina de {profissao} diminui rotações desnecessárias de tronco e fadiga muscular precoce.\n\nOrientações práticas:\n1. Posicione os itens que você usa a cada poucos minutos dentro da chamada zona de alcance primário (sem precisar esticar o braço totalmente).\n2. Ajuste a iluminação do ambiente para evitar reflexos diretos que forcem a inclinação do pescoço.\n3. Alterne tarefas que exigem alta precisão motora com pequenas pausas de mobilidade em pé."
                ),
                (
                    $"Descanso Visual e Descompressão Muscular para {profissao}",
                    $"A fadiga mental e visual na rotina de {profissao} reflete diretamente na contração involuntária da musculatura cervical e suboccipital.\n\nOrientações práticas:\n1. Aplique pausas visuais olhando para longe da área de trabalho por 20 segundos a cada ciclo de foco.\n2. Verifique se seus ombros não estão elevados em direção às orelhas durante momentos de maior demanda ou prazos.\n3. Hidrate-se regularmente ao longo do turno para manter a saúde dos tecidos musculares e articulares."
                ),
                (
                    $"Cuidado com a Circulação dos Membros Inferiores ({profissao})",
                    $"Seja permanecendo sentado ou em pé por longos períodos na rotina de {profissao}, o retorno venoso das pernas precisa ser estimulado ao longo do dia.\n\nOrientações práticas:\n1. Evite cruzar as pernas por mais de 15 minutos seguidos para não comprimir a circulação poplítea e desalinhar o quadril.\n2. Faça movimentos de ponta de pé e calcanhar 10 vezes a cada hora para ativar a panturrilha.\n3. Mantenha a planta dos pés firme no chão ou em apoio ergonômico adequado para sua estatura."
                )
            };

            foreach (var candidato in candidatos)
            {
                var norm = RemoveDiacritics(candidato.Titulo.ToLowerInvariant());
                if (!titulosSet.Contains(norm))
                {
                    return new CriarDicaErgonomiaDto
                    {
                        Titulo = candidato.Titulo,
                        Conteudo = candidato.Conteudo,
                        ImagemIlustracaoUrl = imagemUrl
                    };
                }
            }

            var diaAtual = DateTime.Now.ToString("dd/MM");
            return new CriarDicaErgonomiaDto
            {
                Titulo = $"Check-up Ergonômico do Dia ({diaAtual}) para {profissao}",
                Conteudo = $"Pequenos ajustes posturais ao longo do expediente de {profissao} previnem dores crônicas e melhoram sua disposição diária.\n\nOrientações práticas:\n1. Revise a altura do seu assento e o apoio da região lombar no início do turno.\n2. Faça uma pausa ativa de 2 minutos para alongar pescoço, coluna e punhos.\n3. Observe e corrija compensações posturais quando sentir cansaço no fim da tarde.",
                ImagemIlustracaoUrl = imagemUrl
            };
        }

        private async Task<string?> CallGeminiJsonAsync(string apiKey, string model, string prompt)
        {
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";

            var payload = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = prompt }
                        }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.2,
                    responseMimeType = "application/json"
                }
            };

            var content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json");

            using var response = await _httpClient.PostAsync(url, content);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseJson);

            if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
                candidates.GetArrayLength() > 0)
            {
                var firstCandidate = candidates[0];
                if (firstCandidate.TryGetProperty("content", out var contentElem) &&
                    contentElem.TryGetProperty("parts", out var parts) &&
                    parts.GetArrayLength() > 0 &&
                    parts[0].TryGetProperty("text", out var textElem))
                {
                    return textElem.GetString();
                }
            }

            return null;
        }

        private static string CleanJsonBlock(string raw)
        {
            var trimmed = raw.Trim();
            if (trimmed.StartsWith("```"))
            {
                var firstNewLine = trimmed.IndexOf('\n');
                if (firstNewLine >= 0)
                {
                    trimmed = trimmed[(firstNewLine + 1)..];
                }
                if (trimmed.EndsWith("```"))
                {
                    trimmed = trimmed[..^3];
                }
            }
            return trimmed.Trim();
        }

        /// <summary>
        /// Fallback semântico local caso a chave da API externa não esteja configurada ou esteja sem conexão.
        /// Mapeia sinônimos clínicos/cotidianos para as regiões e objetivos do catálogo.
        /// </summary>
        private static List<RecomendacaoIaResult> RecomendarLocalmenteFallback(
            string queixa,
            List<ExercicioDto> catalogo)
        {
            var normalizedQueixa = RemoveDiacritics(queixa.ToLowerInvariant());

            var mapaSinonimosRegiao = new Dictionary<string, string[]>
            {
                ["Coluna"] = new[]
                {
                    "coluna", "costas", "lombar", "postura", "sentado", "cadeira",
                    "quadril", "ciatico", "hernia", "tronco", "abdominal", "pelvica", "curvado"
                },
                ["Pescoço"] = new[]
                {
                    "pescoco", "cervical", "cabeca", "torcicolo", "nuca", "queixo",
                    "monitor", "tela", "olhar", "tensao", "estresse", "enxaqueca", "trapézio", "trapezio"
                },
                ["Braços"] = new[]
                {
                    "braco", "bracos", "punho", "mao", "maos", "dedo", "dedos", "digitar",
                    "digitacao", "teclado", "mouse", "tendinite", "ler", "dort", "formigamento",
                    "ombro", "ombros", "cotovelo", "antebraco", "triceps", "carpo"
                },
                ["Pernas"] = new[]
                {
                    "perna", "pernas", "joelho", "joelhos", "panturrilha", "calcanhar",
                    "pe", "pes", "coxa", "quadriceps", "isquiotibiais", "caminhar",
                    "em pe", "corrida", "tornozelo", "caibra", "circulacao"
                }
            };

            var buscaForca = normalizedQueixa.Contains("forca") ||
                             normalizedQueixa.Contains("fortalece") ||
                             normalizedQueixa.Contains("estabilidade") ||
                             normalizedQueixa.Contains("fraco");

            var buscaAlongamento = normalizedQueixa.Contains("alonga") ||
                                   normalizedQueixa.Contains("dor") ||
                                   normalizedQueixa.Contains("tensao") ||
                                   normalizedQueixa.Contains("travad") ||
                                   normalizedQueixa.Contains("rigidez") ||
                                   normalizedQueixa.Contains("alivio");

            var pontuacoes = new List<(ExercicioDto Exercicio, int Score, string Motivo)>();

            foreach (var ex in catalogo)
            {
                var score = 0;
                var regiaoNorm = RemoveDiacritics(ex.RegiaoCorpo.ToLowerInvariant());
                var tituloNorm = RemoveDiacritics(ex.Titulo.ToLowerInvariant());
                var descNorm = RemoveDiacritics(ex.DescricaoPassoAPasso.ToLowerInvariant());
                var objNorm = RemoveDiacritics(ex.Objetivo.ToLowerInvariant());

                // 1. Verifica sinônimos da região do corpo
                if (mapaSinonimosRegiao.TryGetValue(ex.RegiaoCorpo, out var termosRegiao))
                {
                    foreach (var termo in termosRegiao)
                    {
                        if (normalizedQueixa.Contains(termo))
                        {
                            score += 5;
                        }
                    }
                }

                // 2. Verifica correspondência direta de palavras no título e descrição
                var palavrasQueixa = normalizedQueixa
                    .Split(new[] { ' ', ',', '.', ';', '-', '/', '?', '!' }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(p => p.Length >= 3);

                foreach (var palavra in palavrasQueixa)
                {
                    if (tituloNorm.Contains(palavra)) score += 6;
                    if (descNorm.Contains(palavra)) score += 3;
                    if (regiaoNorm.Contains(palavra)) score += 5;
                }

                // 3. Ajusta peso por objetivo (força vs alongamento)
                if (buscaForca && objNorm.Contains("forca")) score += 3;
                if (buscaAlongamento && objNorm.Contains("alongamento")) score += 2;

                if (score > 0)
                {
                    var motivo = $"Recomendado para {ex.RegiaoCorpo.ToLowerInvariant()} ({ex.Objetivo}): auxilia no alívio e mobilidade relacionados à sua queixa.";
                    pontuacoes.Add((ex, score, motivo));
                }
            }

            // Se nenhuma palavra-chave específica bateu, retorna os principais exercícios de alongamento geral (pescoço, coluna e braços)
            if (pontuacoes.Count == 0)
            {
                return catalogo
                    .Take(3)
                    .Select(e => new RecomendacaoIaResult
                    {
                        ExercicioId = e.Id,
                        MotivoRecomendacao = $"Exercício global de {e.Objetivo} para a região de {e.RegiaoCorpo.ToLowerInvariant()}."
                    })
                    .ToList();
            }

            return pontuacoes
                .OrderByDescending(p => p.Score)
                .Take(4)
                .Select(p => new RecomendacaoIaResult
                {
                    ExercicioId = p.Exercicio.Id,
                    MotivoRecomendacao = p.Motivo
                })
                .ToList();
        }

        private static string RemoveDiacritics(string text)
        {
            var normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder(normalizedString.Length);

            foreach (var c in normalizedString)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}

