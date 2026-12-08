using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fisio_Solutions_API.DTOs;
using Fisio_Solutions_API.Models;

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

        public async Task<List<RecomendacaoIaResult>> RecomendarExerciciosPorProfissaoAsync(
            string profissao,
            List<ExercicioDto> catalogoExercicios)
        {
            if (catalogoExercicios.Count == 0)
            {
                return new List<RecomendacaoIaResult>();
            }

            var profissaoLimpa = string.IsNullOrWhiteSpace(profissao)
                ? "Paciente"
                : profissao.Trim();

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

                    var prompt = $@"Você é um fisioterapeuta especialista em saúde ocupacional e ergonomia.
Analise a profissão informada pelo usuário ao criar sua conta e selecione de 3 a 5 exercícios do catálogo abaixo para compor sua playlist inicial preventiva (""Playlist para {profissaoLimpa}"").
Priorize as regiões corporais mais exigidas e os riscos ergonômicos típicos dessa profissão.

Profissão do usuário: ""{profissaoLimpa}""

Catálogo de exercícios disponíveis (JSON):
{JsonSerializer.Serialize(catalogoResumo)}

Retorne APENAS um array JSON válido (sem blocos markdown) no seguinte formato exato:
[
  {{
    ""exercicioId"": 1,
    ""motivoRecomendacao"": ""Explicação curta e direta (1 frase) do porquê este exercício foi incluído na playlist para {profissaoLimpa}.""
  }}
]";

                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(7));
                    var responseText = await CallGeminiJsonAsync(apiKey, model, prompt, cts.Token);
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
                                .Take(5)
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
                    _logger.LogWarning(ex, "Falha ao consultar API do Gemini para playlist inicial da profissão '{Profissao}'. Utilizando motor ocupacional local como fallback.", profissaoLimpa);
                }
            }
            else
            {
                _logger.LogInformation("Chave Gemini:ApiKey não configurada. Gerando playlist inicial ocupacional localmente para '{Profissao}'.", profissaoLimpa);
            }

            return RecomendarLocalmentePorProfissaoFallback(profissaoLimpa, catalogoExercicios);
        }

        public async Task<CriarDicaErgonomiaDto> GerarDicaErgonomiaPorProfissaoAsync(
            string profissao,
            List<string> titulosExistentes,
            string? categoriaPreferida = null)
        {
            var profissaoLimpa = string.IsNullOrWhiteSpace(profissao)
                ? "Profissional de Escritório"
                : profissao.Trim();

            var categoriaBase = InferirCategoriaPorProfissao(profissaoLimpa, categoriaPreferida);
            var imagemCategoria = CategoriasErgonomia.ObterImagemPorCategoria(categoriaBase);

            var apiKey = _configuration["Gemini:ApiKey"]
                      ?? Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            var model = _configuration["Gemini:Model"] ?? "gemini-2.5-flash";

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                try
                {
                    var listaEvitar = titulosExistentes.Count > 0
                        ? string.Join(", ", titulosExistentes.Select(t => $"\"{t}\""))
                        : "Nenhuma";

                    var instrucaoCategoria = CategoriasErgonomia.TryNormalizar(categoriaPreferida, out _)
                        ? $@"A dica DEVE pertencer obrigatoriamente à categoria ""{categoriaBase}""."
                        : $@"Classifique a profissão ""{profissaoLimpa}"" em uma das duas categorias existentes no sistema: ""{CategoriasErgonomia.Escritorio}"" (trabalho sentado, computador, administrativo, estudos) ou ""{CategoriasErgonomia.TrabalhoPesado}"" (esforço físico, levantamento de cargas, construção, estoque, indústria, manutenção, trabalho braçal ou em pé constante). Sugestão inicial: ""{categoriaBase}"".";

                    var prompt = $@"Você é um fisioterapeuta especialista em saúde ocupacional e ergonomia.
Crie uma nova dica diária de ergonomia altamente prática e personalizada para um usuário cuja profissão é: ""{profissaoLimpa}"".
{instrucaoCategoria}

Dicas já cadastradas (NÃO repita estes temas/títulos): {listaEvitar}

A dica deve seguir exatamente a estrutura das demais dicas do aplicativo:
- Um título claro e direto (máximo 120 caracteres) adaptado à realidade da categoria e de {profissaoLimpa}.
- O campo ""categoria"" preenchido EXATAMENTE com ""{CategoriasErgonomia.Escritorio}"" ou ""{CategoriasErgonomia.TrabalhoPesado}"".
- Um conteúdo dividido em um parágrafo introdutório curto explicando o benefício, seguido de uma seção ""Orientações práticas:"" com 3 itens numerados (1., 2., 3.).

Retorne APENAS um objeto JSON válido (sem blocos markdown) no seguinte formato exato:
{{
  ""titulo"": ""Título da dica aqui"",
  ""categoria"": ""{categoriaBase}"",
  ""conteudo"": ""Parágrafo introdutório...\n\nOrientações práticas:\n1. Primeira orientação.\n2. Segunda orientação.\n3. Terceira orientação.""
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
                            var categoriaFinal = CategoriasErgonomia.TryNormalizar(categoriaPreferida, out var forcarCat)
                                ? forcarCat
                                : (CategoriasErgonomia.TryNormalizar(dicaGerada.Categoria, out var catIa) ? catIa : categoriaBase);

                            dicaGerada.Categoria = categoriaFinal;
                            dicaGerada.ImagemIlustracaoUrl = CategoriasErgonomia.ObterImagemPorCategoria(categoriaFinal);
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
                _logger.LogInformation("Chave Gemini:ApiKey não configurada. Gerando dica de ergonomia personalizada localmente para a profissão '{Profissao}' ({Categoria}).", profissaoLimpa, categoriaBase);
            }

            return GerarDicaLocalPorProfissaoFallback(profissaoLimpa, categoriaBase, titulosExistentes, imagemCategoria);
        }

        private static string InferirCategoriaPorProfissao(string profissao, string? categoriaPreferida)
        {
            if (CategoriasErgonomia.TryNormalizar(categoriaPreferida, out var preferida))
            {
                return preferida;
            }

            var norm = RemoveDiacritics(profissao.ToLowerInvariant());

            var termosTrabalhoPesado = new[]
            {
                "pedreiro", "construcao", "servente", "obra", "mecanico", "eletricista",
                "encanador", "estoquista", "almoxarif", "logistica", "carregador", "entregador",
                "marceneiro", "carpinteiro", "soldador", "serralheiro", "metalurg", "operador",
                "industria", "fabrica", "producao", "agricultor", "rural", "lavrador", "jardineiro",
                "limpeza", "faxin", "zelador", "servicos gerais", "cozinheir", "padeiro", "acougueiro",
                "enferm", "cuidador", "maca", "bombeiro", "policial", "seguranca", "vigilante",
                "garcom", "repositor", "montador", "pintor", "frete", "caminhoneiro", "pesado", "bracal"
            };

            foreach (var termo in termosTrabalhoPesado)
            {
                if (norm.Contains(termo))
                {
                    return CategoriasErgonomia.TrabalhoPesado;
                }
            }

            return CategoriasErgonomia.Escritorio;
        }

        private static CriarDicaErgonomiaDto GerarDicaLocalPorProfissaoFallback(
            string profissao,
            string categoria,
            List<string> titulosExistentes,
            string imagemUrl)
        {
            var titulosSet = titulosExistentes
                .Select(t => RemoveDiacritics(t.ToLowerInvariant()))
                .ToHashSet();

            var candidatos = categoria == CategoriasErgonomia.TrabalhoPesado
                ? new List<(string Titulo, string Conteudo)>
                {
                    (
                        $"Proteção Lombar e Levantamento Seguro na Rotina de {profissao}",
                        $"Atividades com exigência física intensa na atuação como {profissao} requerem biomecânica adequada para proteger os discos intervertebrais contra sobrecargas.\n\nOrientações práticas:\n1. Ao erguer cargas ou equipamentos do solo, dobre os joelhos mantendo a coluna alinhada e use a força da musculatura das coxas.\n2. Segure objetos pesados sempre próximos ao centro do corpo e nunca gire o tronco sustentando peso; mova os pés para virar.\n3. Divida cargas excessivas ou utilize carrinhos e apoios mecânicos sempre que disponíveis."
                    ),
                    (
                        $"Prevenção de Sobrecarga em Ombros e Punhos ({profissao})",
                        $"O manuseio frequente de ferramentas e materiais na rotina de {profissao} exige estabilidade articular nos membros superiores.\n\nOrientações práticas:\n1. Evite manter os braços elevados acima da linha dos ombros por longos períodos; aproxime-se do ponto de trabalho com apoios seguros.\n2. Mantenha os punhos firmes e alinhados ao aplicar força manual, evitando torções bruscas em fim de amplitude.\n3. Alterne o uso de grupos musculares entre tarefas pesadas e tarefas de menor impacto ao longo do turno."
                    ),
                    (
                        $"Recuperação Muscular, Hidratação e Trabalho em Pé ({profissao})",
                        $"Jornadas dinâmicas e em pé na rotina de {profissao} aumentam o gasto energético e o impacto sobre joelhos, tornozelos e coluna lombar.\n\nOrientações práticas:\n1. Utilize calçados adequados com bom amortecimento e evite permanecer com os joelhos totalmente travados quando estiver parado.\n2. Realize breves pausas de recuperação muscular e mantenha hidratação regular para evitar fadiga precoce e cãibras.\n3. Antes de iniciar esforços mais intensos, faça movimentos leves de mobilidade articular nos ombros, quadril e coluna."
                    )
                }
                : new List<(string Titulo, string Conteudo)>
                {
                    (
                        $"Ergonomia no Escritório para {profissao}: Alinhamento Cervical e Lombar",
                        $"Na rotina de escritório como {profissao}, manter o alinhamento da coluna sentada evita sobrecarga nos discos lombares e tensão nos ombros ao final do expediente.\n\nOrientações práticas:\n1. Apoie totalmente a região lombar no encosto da cadeira mantendo joelhos e quadris próximos a 90 graus.\n2. Posicione a tela na altura dos olhos para evitar projetar a cabeça para a frente durante a leitura.\n3. A cada 50 minutos sentado, levante-se por 2 minutos e solte a tensão dos ombros."
                    ),
                    (
                        $"Prevenção de LER/DORT na Mesa de Trabalho ({profissao})",
                        $"O uso contínuo de teclado e mouse na atuação como {profissao} exige posicionamento neutro das articulações dos membros superiores.\n\nOrientações práticas:\n1. Mantenha os cotovelos próximos ao tronco apoiados na altura da mesa para aliviar o músculo trapézio.\n2. Evite apoiar os punhos diretamente sobre quinas vivas da mesa durante a digitação.\n3. Realize rotações suaves de punhos e abertura dos dedos por 30 segundos entre blocos intensos de trabalho."
                    ),
                    (
                        $"Descanso Visual e Organização da Estação de Trabalho para {profissao}",
                        $"A fadiga visual diante de telas na rotina de {profissao} provoca contração reflexa da musculatura cervical e dores de cabeça.\n\nOrientações práticas:\n1. Pratique a pausa visual olhando para um ponto distante a 6 metros por 20 segundos a cada 20 minutos de foco.\n2. Mantenha objetos de uso constante (mouse, caderno, telefone) na zona de alcance próximo para evitar torções repetidas.\n3. Ajuste o brilho do monitor e a iluminação da sala para eliminar reflexos diretos na tela."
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
                        Categoria = categoria,
                        Conteudo = candidato.Conteudo,
                        ImagemIlustracaoUrl = imagemUrl
                    };
                }
            }

            var diaAtual = DateTime.Now.ToString("dd/MM");
            return categoria == CategoriasErgonomia.TrabalhoPesado
                ? new CriarDicaErgonomiaDto
                {
                    Titulo = $"Check-up Ergonômico de Campo ({diaAtual}) para {profissao}",
                    Categoria = categoria,
                    Conteudo = $"Cuidados diários com a postura operacional na rotina de {profissao} reduzem o risco de lesões osteomusculares e preservam sua energia.\n\nOrientações práticas:\n1. Prepare as articulações com 2 minutos de mobilidade leve antes de iniciar o manuseio de peso.\n2. Priorize a força das pernas e o abdômen firme sempre que precisar agachar ou erguer materiais.\n3. Respeite microintervalos de recuperação e hidratação ao longo do turno.",
                    ImagemIlustracaoUrl = imagemUrl
                }
                : new CriarDicaErgonomiaDto
                {
                    Titulo = $"Check-up Ergonômico de Escritório ({diaAtual}) para {profissao}",
                    Categoria = categoria,
                    Conteudo = $"Pequenos ajustes na estação de trabalho de {profissao} previnem dores cervicais e lombares ao longo da semana.\n\nOrientações práticas:\n1. Confira a altura do assento, o apoio dos pés e o encosto lombar ao iniciar o expediente.\n2. Faça uma pausa ativa de 2 minutos a cada hora para caminhar e alongar pescoço e punhos.\n3. Corrija a postura caso perceba os ombros elevados ou o tronco inclinado sobre a mesa.",
                    ImagemIlustracaoUrl = imagemUrl
                };
        }

        private async Task<string?> CallGeminiJsonAsync(string apiKey, string model, string prompt, CancellationToken cancellationToken = default)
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

            using var response = await _httpClient.PostAsync(url, content, cancellationToken);
            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync(cancellationToken);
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

        private static List<RecomendacaoIaResult> RecomendarLocalmentePorProfissaoFallback(
            string profissao,
            List<ExercicioDto> catalogo)
        {
            var categoriaOcupacional = InferirCategoriaPorProfissao(profissao, null);
            var norm = RemoveDiacritics(profissao.ToLowerInvariant());

            // Constrói uma queixa ocupacional sintética para aproveitar o motor semântico e complementar por regiões prioritárias
            string perfilSintetico;
            string[] regioesPrioritarias;

            if (norm.Contains("motorista") || norm.Contains("caminhoneiro") || norm.Contains("uber") || norm.Contains("piloto"))
            {
                perfilSintetico = "sentado dirigindo lombar coluna pescoco pernas panturrilha circulacao";
                regioesPrioritarias = new[] { "Coluna", "Pescoço", "Pernas", "Braços" };
            }
            else if (norm.Contains("professor") || norm.Contains("vendedor") || norm.Contains("atendente") || norm.Contains("enferm") || norm.Contains("cozinheir") || norm.Contains("garcom"))
            {
                perfilSintetico = "em pe caminhar pernas panturrilha lombar coluna ombros bracos";
                regioesPrioritarias = new[] { "Pernas", "Coluna", "Braços", "Pescoço" };
            }
            else if (categoriaOcupacional == CategoriasErgonomia.TrabalhoPesado)
            {
                perfilSintetico = "lombar coluna forca estabilidade ombros bracos pernas joelho";
                regioesPrioritarias = new[] { "Coluna", "Pernas", "Braços", "Pescoço" };
            }
            else
            {
                // Escritório, TI, administrativo, design, estudantes, etc.
                perfilSintetico = "sentado computador monitor teclado mouse digitar punho pescoco cervical coluna lombar";
                regioesPrioritarias = new[] { "Pescoço", "Braços", "Coluna", "Pernas" };
            }

            var selecionados = new List<RecomendacaoIaResult>();
            var usados = new HashSet<int>();

            // Garante cobertura equilibrada das regiões prioritárias da profissão
            foreach (var regiao in regioesPrioritarias)
            {
                var candidato = catalogo.FirstOrDefault(e =>
                    !usados.Contains(e.Id) &&
                    string.Equals(e.RegiaoCorpo, regiao, StringComparison.OrdinalIgnoreCase));

                if (candidato != null)
                {
                    usados.Add(candidato.Id);
                    selecionados.Add(new RecomendacaoIaResult
                    {
                        ExercicioId = candidato.Id,
                        MotivoRecomendacao = $"Selecionado preventivamente para a rotina de {profissao} ({candidato.RegiaoCorpo})."
                    });
                }

                if (selecionados.Count >= 4)
                {
                    break;
                }
            }

            if (selecionados.Count < 4)
            {
                var extras = RecomendarLocalmenteFallback(perfilSintetico, catalogo);
                foreach (var extra in extras)
                {
                    if (usados.Add(extra.ExercicioId))
                    {
                        selecionados.Add(extra);
                        if (selecionados.Count >= 4) break;
                    }
                }
            }

            return selecionados;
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

