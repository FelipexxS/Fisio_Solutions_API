using Fisio_Solutions_API.Models;
using Fisio_Solutions_API.Services;
using Microsoft.EntityFrameworkCore;

namespace Fisio_Solutions_API.Data
{
    public static class DbInitializer
    {
        public static void Initialize(AppDbContext context, IPasswordHasher? passwordHasher = null)
        {
            context.Database.EnsureCreated();

            // Cria as tabelas caso o arquivo SQLite fisiosolutions.db já existisse previamente de uma versão anterior
            context.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""Exercicios"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Exercicios"" PRIMARY KEY AUTOINCREMENT,
                    ""Titulo"" TEXT NOT NULL,
                    ""RegiaoCorpo"" TEXT NOT NULL,
                    ""Objetivo"" TEXT NULL,
                    ""DescricaoPassoAPasso"" TEXT NULL,
                    ""ImagemIlustracaoUrl"" TEXT NULL,
                    ""VideoUrl"" TEXT NULL,
                    ""RepeticaoSugerida"" TEXT NULL,
                    ""DuracaoSegundos"" INTEGER NOT NULL DEFAULT 30,
                    ""Ativo"" INTEGER NOT NULL DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS ""Listas_Exercicios"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Listas_Exercicios"" PRIMARY KEY AUTOINCREMENT,
                    ""UsuarioId"" INTEGER NOT NULL,
                    ""NomeLista"" TEXT NOT NULL,
                    ""Categoria"" TEXT NULL,
                    ""CreatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_Listas_Exercicios_Users_UsuarioId"" FOREIGN KEY (""UsuarioId"") REFERENCES ""Users"" (""Id"") ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS ""Lista_Exercicio_Itens"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Lista_Exercicio_Itens"" PRIMARY KEY AUTOINCREMENT,
                    ""ListaId"" INTEGER NOT NULL,
                    ""ExercicioId"" INTEGER NOT NULL,
                    ""OrdemPosicao"" INTEGER NOT NULL,
                    CONSTRAINT ""FK_Lista_Exercicio_Itens_Exercicios_ExercicioId"" FOREIGN KEY (""ExercicioId"") REFERENCES ""Exercicios"" (""Id"") ON DELETE RESTRICT,
                    CONSTRAINT ""FK_Lista_Exercicio_Itens_Listas_Exercicios_ListaId"" FOREIGN KEY (""ListaId"") REFERENCES ""Listas_Exercicios"" (""Id"") ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS ""Dicas_Ergonomia"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Dicas_Ergonomia"" PRIMARY KEY AUTOINCREMENT,
                    ""Titulo"" TEXT NOT NULL,
                    ""Categoria"" TEXT NOT NULL DEFAULT 'Escritório',
                    ""Conteudo"" TEXT NOT NULL,
                    ""ImagemIlustracaoUrl"" TEXT NULL,
                    ""Ativo"" INTEGER NOT NULL DEFAULT 1,
                    ""CreatedAt"" TEXT NOT NULL
                );
            ");

            // Garante a adição de novas colunas caso o banco SQLite fisiosolutions.db já existisse de uma versão anterior
            var connection = context.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
            {
                connection.Open();
            }

            var hasVideoUrlColumn = false;
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"PRAGMA table_info(""Exercicios"");";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var columnName = reader["name"]?.ToString();
                    if (string.Equals(columnName, "VideoUrl", StringComparison.OrdinalIgnoreCase))
                    {
                        hasVideoUrlColumn = true;
                        break;
                    }
                }
            }

            if (!hasVideoUrlColumn)
            {
                context.Database.ExecuteSqlRaw(@"ALTER TABLE ""Exercicios"" ADD COLUMN ""VideoUrl"" TEXT NULL;");
            }

            var hasDicaCategoriaColumn = false;
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"PRAGMA table_info(""Dicas_Ergonomia"");";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var columnName = reader["name"]?.ToString();
                    if (string.Equals(columnName, "Categoria", StringComparison.OrdinalIgnoreCase))
                    {
                        hasDicaCategoriaColumn = true;
                        break;
                    }
                }
            }

            if (!hasDicaCategoriaColumn)
            {
                context.Database.ExecuteSqlRaw(@"ALTER TABLE ""Dicas_Ergonomia"" ADD COLUMN ""Categoria"" TEXT NOT NULL DEFAULT 'Escritório';");
            }

            var hasUserRoleColumn = false;
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"PRAGMA table_info(""Users"");";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var columnName = reader["name"]?.ToString();
                    if (string.Equals(columnName, "Role", StringComparison.OrdinalIgnoreCase))
                    {
                        hasUserRoleColumn = true;
                        break;
                    }
                }
            }

            if (!hasUserRoleColumn)
            {
                context.Database.ExecuteSqlRaw(@"ALTER TABLE ""Users"" ADD COLUMN ""Role"" TEXT NOT NULL DEFAULT 'cliente';");
            }

            context.Database.ExecuteSqlRaw(@"UPDATE ""Users"" SET ""Role"" = 'cliente' WHERE ""Role"" IS NULL OR TRIM(""Role"") = '';");

            // Seed padrão de usuário Administrador para gestão (CRUD) de exercícios e dicas de ergonomia
            if (passwordHasher != null)
            {
                const string adminEmail = "admin@fisiosolutions.com";
                var existingAdmin = context.Users.FirstOrDefault(u => u.Email.ToLower() == adminEmail);
                if (existingAdmin == null)
                {
                    var (hash, salt) = passwordHasher.HashPassword("Admin@123");
                    context.Users.Add(new User
                    {
                        FullName = "Administrador Fisio Solutions",
                        BirthDate = "01/01/1990",
                        Email = adminEmail,
                        Profession = "Administrador",
                        Role = UserRoles.Admin,
                        PasswordHash = hash,
                        PasswordSalt = salt,
                        CreatedAt = DateTime.UtcNow
                    });
                    context.SaveChanges();
                }
                else if (existingAdmin.Role != UserRoles.Admin)
                {
                    existingAdmin.Role = UserRoles.Admin;
                    context.SaveChanges();
                }
            }

            var exercicios = new List<Exercicio>
            {
                // Coluna
                new Exercicio
                {
                    Titulo = "Cat-Cow (Gato e Vaca)",
                    RegiaoCorpo = "Coluna",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Apoie os joelhos e mãos no chão em quatro apoios. Ao inspirar, afunde a coluna suavemente em direção ao chão e eleve a cabeça (posição da vaca). Ao expirar, curve a coluna para cima em direção ao teto, recolhendo o pescoço (posição do gato). Repita suavemente de 10 a 12 vezes.",
                    ImagemIlustracaoUrl = "coluna_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=fRmgchMhvzU",
                    RepeticaoSugerida = "10 a 12 repetições",
                    DuracaoSegundos = 30,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Ponte Pélvica (Glute Bridge)",
                    RegiaoCorpo = "Coluna",
                    Objetivo = "força",
                    DescricaoPassoAPasso = "Deite-se de costas com os joelhos dobrados e pés firmes no chão. Contraia o abdômen e eleve o quadril até formar uma linha reta dos ombros aos joelhos. Mantenha a posição por 3 a 5 segundos e retorne devagar. Faça 3 séries de 10 repetições.",
                    ImagemIlustracaoUrl = "coluna_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=Z-dSAVAkC-8",
                    RepeticaoSugerida = "3 séries de 10 repetições",
                    DuracaoSegundos = 45,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Abraço de Joelhos no Peito",
                    RegiaoCorpo = "Coluna",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Deite-se de costas em uma superfície confortável. Dobre os dois joelhos e traga-os em direção ao peito, abraçando as pernas com as mãos. Mantenha a lombar bem apoiada e faça respirações profundas por 30 segundos.",
                    ImagemIlustracaoUrl = "coluna_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=M9O6WcN2NX4",
                    RepeticaoSugerida = "1 série de 30 segundos",
                    DuracaoSegundos = 30,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Exercício do Super-Homem",
                    RegiaoCorpo = "Coluna",
                    Objetivo = "força",
                    DescricaoPassoAPasso = "Deite-se de barriga para baixo com os braços estendidos à frente. Eleve o peito, os braços e as pernas a poucos centímetros do chão, mantendo o pescoço neutro. Mantenha por 3 segundos e retorne. Faça 3 séries de 8 repetições.",
                    ImagemIlustracaoUrl = "coluna_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=rQzF5dMTvaA",
                    RepeticaoSugerida = "3 séries de 8 repetições",
                    DuracaoSegundos = 40,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Rotação de Tronco Deitado",
                    RegiaoCorpo = "Coluna",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Deite-se de costas com os braços abertos em T. Dobre os joelhos e deixe-os cair suavemente para o lado direito, enquanto olha para o lado esquerdo. Mantenha por 20 a 30 segundos e inverta o lado.",
                    ImagemIlustracaoUrl = "coluna_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=Q1FKHldSEgQ",
                    RepeticaoSugerida = "20 a 30 segundos de cada lado",
                    DuracaoSegundos = 60,
                    Ativo = true
                },

                // Pescoço
                new Exercicio
                {
                    Titulo = "Inclinação Lateral do Pescoço",
                    RegiaoCorpo = "Pescoço",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Sentado ereto, incline a cabeça trazendo a orelha direita em direção ao ombro direito. Use a mão direita para aplicar uma leve e suave pressão sobre a cabeça. Mantenha por 25 segundos e repita no lado esquerdo.",
                    ImagemIlustracaoUrl = "pescoco_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=mx0qN_HrURs",
                    RepeticaoSugerida = "25 segundos cada lado",
                    DuracaoSegundos = 50,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Retração Cervical (Queixo Duplo)",
                    RegiaoCorpo = "Pescoço",
                    Objetivo = "força",
                    DescricaoPassoAPasso = "Sentado com as costas retas, deslize a cabeça horizontalmente para trás (como se quisesse fazer um queixo duplo), mantendo o olhar para a frente. Segure por 3 segundos e relaxe. Realize 10 repetições.",
                    ImagemIlustracaoUrl = "pescoco_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=-44s2eafc2A",
                    RepeticaoSugerida = "10 repetições",
                    DuracaoSegundos = 30,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Rotação Cervical Suave",
                    RegiaoCorpo = "Pescoço",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Mantenha os ombros relaxados e gire a cabeça devagar olhando por cima do ombro direito até sentir um alongamento leve. Mantenha por 15 segundos e gire para o esquerdo. Repita 3 vezes de cada lado.",
                    ImagemIlustracaoUrl = "pescoco_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=17M6hkRzSX0",
                    RepeticaoSugerida = "3 vezes de cada lado",
                    DuracaoSegundos = 30,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Alongamento Flexor Anterior",
                    RegiaoCorpo = "Pescoço",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Sentado com a postura ereta, incline suavemente a cabeça para trás, elevando o queixo em direção ao teto. Abra e feche a boca devagar para intensificar o alongamento na parte frontal do pescoço. Mantenha por 20 segundos.",
                    ImagemIlustracaoUrl = "pescoco_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=P0MgHeTxirI",
                    RepeticaoSugerida = "20 segundos",
                    DuracaoSegundos = 20,
                    Ativo = true
                },

                // Braços
                new Exercicio
                {
                    Titulo = "Alongamento de Flexores do Punho",
                    RegiaoCorpo = "Braços",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Estenda o braço direito à frente com a palma voltada para cima. Com a mão esquerda, puxe os dedos para baixo e para trás em direção ao corpo, mantendo o cotovelo esticado. Mantenha por 25 segundos de cada lado.",
                    ImagemIlustracaoUrl = "bracos_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=wJMA-8f0adk",
                    RepeticaoSugerida = "25 segundos cada lado",
                    DuracaoSegundos = 50,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Alongamento de Tríceps sobre a Cabeça",
                    RegiaoCorpo = "Braços",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Eleve o braço direito, dobre o cotovelo e leve a mão atrás das costas. Com a mão esquerda, segure o cotovelo direito e puxe-o suavemente para trás. Mantenha a posição por 20 segundos em cada braço.",
                    ImagemIlustracaoUrl = "bracos_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=Z3bCInsMCMQ",
                    RepeticaoSugerida = "20 segundos cada lado",
                    DuracaoSegundos = 40,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Alongamento Cruzado de Ombro",
                    RegiaoCorpo = "Braços",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Traga o braço direito estendido horizontalmente sobre o peito. Com o braço esquerdo, pressione-o suavemente contra o corpo até sentir o alongamento no ombro e tríceps. Mantenha por 20 segundos de cada lado.",
                    ImagemIlustracaoUrl = "bracos_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=pw4Noz6PAmM",
                    RepeticaoSugerida = "20 segundos cada lado",
                    DuracaoSegundos = 40,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Rotação de Punhos e Antebraço",
                    RegiaoCorpo = "Braços",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Feche as mãos levemente em punho e faça movimentos circulares lentos 10 vezes no sentido horário e 10 vezes no sentido anti-horário. Abra e feche a palma das mãos energicamente 15 vezes.",
                    ImagemIlustracaoUrl = "bracos_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=cRdD6T----Y",
                    RepeticaoSugerida = "10 rotações cada sentido",
                    DuracaoSegundos = 30,
                    Ativo = true
                },

                // Pernas
                new Exercicio
                {
                    Titulo = "Alongamento de Isquiotibiais",
                    RegiaoCorpo = "Pernas",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Sentado na ponta de uma cadeira, estenda uma perna à frente apoiando o calcanhar no chão. Mantenha a coluna ereta e incline o tronco suavemente para a frente a partir do quadril. Mantenha por 30 segundos em cada perna.",
                    ImagemIlustracaoUrl = "pernas_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=es0jTRpXcPg",
                    RepeticaoSugerida = "30 segundos cada perna",
                    DuracaoSegundos = 60,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Alongamento de Panturrilha na Parede",
                    RegiaoCorpo = "Pernas",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Apoie as mãos em uma parede e dê um passo para trás com a perna direita, mantendo o calcanhar no chão e o joelho esticado. Dobre o joelho esquerdo para a frente até sentir a panturrilha direita. Mantenha 30 segundos de cada lado.",
                    ImagemIlustracaoUrl = "pernas_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=kc2glDjeNfQ",
                    RepeticaoSugerida = "30 segundos cada lado",
                    DuracaoSegundos = 60,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Alongamento de Quadríceps em Pé",
                    RegiaoCorpo = "Pernas",
                    Objetivo = "alongamento",
                    DescricaoPassoAPasso = "Em pé, apoie uma mão na parede para equilíbrio. Dobre o joelho direito trazendo o calcanhar ao glúteo e segure o tornozelo com a mão direita. Mantenha os joelhos alinhados e o corpo ereto por 25 segundos. Inverta o lado.",
                    ImagemIlustracaoUrl = "pernas_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=cnmKbSCB0F0",
                    RepeticaoSugerida = "25 segundos cada perna",
                    DuracaoSegundos = 50,
                    Ativo = true
                },
                new Exercicio
                {
                    Titulo = "Elevação de Calcanhares",
                    RegiaoCorpo = "Pernas",
                    Objetivo = "força",
                    DescricaoPassoAPasso = "Em pé com os pés afastados na largura do quadril, eleve-se sobre a ponta dos pés contraindo a panturrilha no topo. Desça suavemente até encostar o calcanhar no chão. Realize 3 séries de 12 repetições.",
                    ImagemIlustracaoUrl = "pernas_placeholder",
                    VideoUrl = "https://www.youtube.com/watch?v=AWm6Hc7nw3g",
                    RepeticaoSugerida = "3 séries de 12 repetições",
                    DuracaoSegundos = 45,
                    Ativo = true
                }
            };

            if (!context.Exercicios.Any())
            {
                context.Exercicios.AddRange(exercicios);
                context.SaveChanges();
            }
            else
            {
                var existentes = context.Exercicios.ToList();
                var houveAlteracao = false;

                foreach (var seed in exercicios)
                {
                    var existente = existentes.FirstOrDefault(e =>
                        string.Equals(e.Titulo, seed.Titulo, StringComparison.OrdinalIgnoreCase));

                    if (existente == null)
                    {
                        context.Exercicios.Add(seed);
                        houveAlteracao = true;
                    }
                    else
                    {
                        if (existente.VideoUrl != seed.VideoUrl)
                        {
                            existente.VideoUrl = seed.VideoUrl;
                            houveAlteracao = true;
                        }

                        if (existente.ImagemIlustracaoUrl != seed.ImagemIlustracaoUrl)
                        {
                            existente.ImagemIlustracaoUrl = seed.ImagemIlustracaoUrl;
                            houveAlteracao = true;
                        }
                    }
                }

                if (houveAlteracao)
                {
                    context.SaveChanges();
                }
            }

            var dicas = new List<DicaErgonomia>
            {
                // Categoria: Escritório
                new DicaErgonomia
                {
                    Titulo = "Altura Correta do Monitor e Distância dos Olhos",
                    Categoria = CategoriasErgonomia.Escritorio,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemEscritorio,
                    Conteudo = "No ambiente de escritório, posicionar o monitor adequadamente na estação de trabalho previne dores cervicais e fadiga visual durante longas jornadas em frente ao computador.\n\nPrincipais orientações:\n1. Mantenha o topo da tela na altura dos seus olhos ou ligeiramente abaixo para não forçar o pescoço.\n2. A distância entre a tela e seus olhos deve equivaler ao comprimento de um braço estendido (aproximadamente 50 a 70 cm).\n3. Incline levemente o monitor para trás (10 a 20 graus) e posicione-o perpendicularmente às janelas para evitar reflexos.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "Ajuste da Cadeira e Postura Sentada",
                    Categoria = CategoriasErgonomia.Escritorio,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemEscritorio,
                    Conteudo = "Em rotinas administrativas e de escritório, uma cadeira bem regulada distribui o peso corporal de forma uniforme e reduz a compressão sobre os discos da coluna lombar.\n\nComo ajustar sua cadeira:\n1. Regule a altura do assento para que os joelhos formem um ângulo de 90 graus e os pés fiquem totalmente apoiados no chão ou em apoio ergonômico.\n2. Encoste toda a região lombar no suporte da cadeira para preservar a curvatura natural da coluna.\n3. Ajuste os apoios de braço na altura da mesa para manter cotovelos a 90 graus e ombros relaxados.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "Posicionamento do Teclado e Mouse (Prevenção LER/DORT)",
                    Categoria = CategoriasErgonomia.Escritorio,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemEscritorio,
                    Conteudo = "LER (Lesão por Esforço Repetitivo) e DORT (Distúrbios Osteomusculares Relacionados ao Trabalho) são comuns em profissionais de escritório que digitam por várias horas seguidas.\n\nRecomendações fundamentais:\n1. Posicione o teclado e o mouse lado a lado, no mesmo nível da mesa e próximos ao tronco.\n2. Mantenha os punhos retos e neutros durante a digitação, evitando dobrá-los para cima ou apoiá-los em quinas rígidas.\n3. Utilize apoios macios de punho e alterne comandos do mouse com atalhos de teclado para reduzir esforços repetitivos.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "A Regra 20-20-20 para Alívio do Cansaço Visual",
                    Categoria = CategoriasErgonomia.Escritorio,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemEscritorio,
                    Conteudo = "O foco contínuo em planilhas, textos e telas no escritório reduz pela metade a frequência de piscadas, causando ressecamento ocular e cefaleia tensional.\n\nComo praticar a regra 20-20-20:\n1. A cada 20 minutos contínuos de trabalho diante do computador...\n2. Desvie o olhar para um ponto ou objeto localizado a pelo menos 6 metros (20 pés) de distância.\n3. Mantenha o foco nesse ponto distante por 20 segundos piscando suavemente para relaxar a musculatura ocular.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "Pausas Ativas e Microintervalos Durante a Jornada",
                    Categoria = CategoriasErgonomia.Escritorio,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemEscritorio,
                    Conteudo = "Permanecer sentado na mesa de escritório por mais de 1 hora ininterrupta reduz o retorno venoso das pernas e aumenta a rigidez na coluna e no trapézio.\n\nHábitos saudáveis no expediente:\n1. Faça micropausas de 2 a 3 minutos a cada 50 ou 60 minutos para levantar-se da cadeira, caminhar e buscar água.\n2. Aproveite esses intervalos para alongar suavemente pescoço, ombros, costas e punhos.\n3. Evite cruzar as pernas por longos períodos enquanto estiver sentado na estação de trabalho.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },

                // Categoria: Trabalho Pesado
                new DicaErgonomia
                {
                    Titulo = "Técnica Segura para Levantamento Manual de Cargas",
                    Categoria = CategoriasErgonomia.TrabalhoPesado,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemTrabalhoPesado,
                    Conteudo = "No trabalho pesado em obras, estoques e indústria, erguer caixas ou materiais curvando as costas é uma das principais causas de hérnia de disco e lombalgia aguda.\n\nOrientações biomecânicas essenciais:\n1. Posicione-se bem próximo da carga com os pés afastados na largura dos ombros para garantir equilíbrio.\n2. Agache dobrando os joelhos e o quadril, mantendo a coluna reta, a cabeça alinhada e o abdômen firme — impulsione a subida com a força das pernas.\n3. Mantenha o volume colado ao tronco e nunca gire a cintura carregando peso; mova os pés para mudar de direção.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "Uso de Auxílios Mecânicos e Transporte em Equipe",
                    Categoria = CategoriasErgonomia.TrabalhoPesado,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemTrabalhoPesado,
                    Conteudo = "Reduzir o esforço braçal direto no transporte de materiais pesados preserva as articulações dos ombros, joelhos e coluna ao longo de toda a carreira profissional.\n\nBoas práticas operacionais:\n1. Utilize carrinhos de carga, paleteiras, cintas ou talhas sempre que o objeto for volumoso ou o percurso for extenso.\n2. Sempre empurre o carrinho utilizando o impulso das pernas e o peso do corpo em vez de puxá-lo de costas, evitando sobrecarga lombar.\n3. Se a carga exceder seu limite seguro individual ou tiver pega instável, divida o levantamento de forma sincronizada com um colega.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "Postura em Trabalho Agachado, Ajoelhado ou Acima dos Ombros",
                    Categoria = CategoriasErgonomia.TrabalhoPesado,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemTrabalhoPesado,
                    Conteudo = "Atividades de manutenção, montagem e construção frequentemente exigem alcance elevado ou trabalho próximo ao solo, gerando alta tensão em tendões e articulações.\n\nComo proteger seu corpo:\n1. Evite sustentar ferramentas com os braços acima da linha dos ombros por muito tempo; utilize escadas ou plataformas seguras para elevar sua posição.\n2. Em serviços no nível do chão, apoie um dos joelhos sobre joelheira de proteção ou tapete de EVA em vez de trabalhar com o tronco dobrado e pernas esticadas.\n3. Segure ferramentas pesadas próximas ao eixo do corpo para reduzir o braço de alavanca sobre os punhos e a coluna.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "Recuperação Muscular, Hidratação e Rodízio no Trabalho Pesado",
                    Categoria = CategoriasErgonomia.TrabalhoPesado,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemTrabalhoPesado,
                    Conteudo = "O esforço físico intenso e contínuo acelera a fadiga muscular, diminuindo a coordenação motora e aumentando o risco de distensões e acidentes.\n\nEstratégias de prevenção diária:\n1. Realize 2 a 3 minutos de mobilidade articular leve (ombros, quadril, coluna e joelhos) antes de iniciar atividades de força ou impacto.\n2. Sempre que possível, alterne tarefas pesadas e repetitivas com etapas mais leves do serviço para permitir recuperação dos grupos musculares.\n3. Faça pausas breves em área ventilada e mantenha hidratação frequente para prevenir cãibras e exaustão térmica.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                },
                new DicaErgonomia
                {
                    Titulo = "Trabalho em Pé Prolongado, Amortecimento e Calçados de Segurança",
                    Categoria = CategoriasErgonomia.TrabalhoPesado,
                    ImagemIlustracaoUrl = CategoriasErgonomia.ImagemTrabalhoPesado,
                    Conteudo = "Permanecer em pé durante todo o turno sobre pisos rígidos sobrecarrega calcanhares, joelhos e a curvatura lombar, além de dificultar a circulação nas pernas.\n\nCuidados indispensáveis:\n1. Utilize botas ou calçados de segurança (EPI) bem ajustados e com palmilhas de absorção de impacto em boas condições.\n2. Em bancadas fixas, apoie um dos pés alternadamente sobre um pequeno suporte ou degrau de 10 a 15 cm para aliviar a tensão na lombar.\n3. Evite manter os joelhos totalmente travados para trás; conserve um leve destravamento e alterne o peso corporal entre as pernas.",
                    Ativo = true,
                    CreatedAt = DateTime.UtcNow
                }
            };

            if (!context.DicasErgonomia.Any())
            {
                context.DicasErgonomia.AddRange(dicas);
                context.SaveChanges();
            }
            else
            {
                var dicasExistentes = context.DicasErgonomia.ToList();
                var houveAlteracaoDicas = false;

                foreach (var seed in dicas)
                {
                    var existente = dicasExistentes.FirstOrDefault(d =>
                        string.Equals(d.Titulo, seed.Titulo, StringComparison.OrdinalIgnoreCase));

                    if (existente == null)
                    {
                        context.DicasErgonomia.Add(seed);
                        houveAlteracaoDicas = true;
                    }
                    else
                    {
                        if (existente.Categoria != seed.Categoria ||
                            existente.ImagemIlustracaoUrl != seed.ImagemIlustracaoUrl ||
                            existente.Conteudo != seed.Conteudo)
                        {
                            existente.Categoria = seed.Categoria;
                            existente.ImagemIlustracaoUrl = seed.ImagemIlustracaoUrl;
                            existente.Conteudo = seed.Conteudo;
                            houveAlteracaoDicas = true;
                        }
                    }
                }

                // Garante que eventuais dicas personalizadas já criadas anteriormente tenham categoria e imagem válidas
                foreach (var existente in dicasExistentes)
                {
                    var categoriaValida = CategoriasErgonomia.NormalizarOuPadrao(
                        existente.Categoria,
                        existente.ImagemIlustracaoUrl);
                    var imagemEsperada = CategoriasErgonomia.ObterImagemPorCategoria(categoriaValida);

                    if (existente.Categoria != categoriaValida)
                    {
                        existente.Categoria = categoriaValida;
                        houveAlteracaoDicas = true;
                    }

                    if (existente.ImagemIlustracaoUrl != imagemEsperada)
                    {
                        existente.ImagemIlustracaoUrl = imagemEsperada;
                        houveAlteracaoDicas = true;
                    }
                }

                if (houveAlteracaoDicas)
                {
                    context.SaveChanges();
                }
            }
        }
    }
}


