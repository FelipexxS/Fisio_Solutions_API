# Documento de Modelagem Relacional — Fisio Solutions API

## 1. Visão Geral

Este documento apresenta a **Modelagem Relacional de Dados** do sistema **Fisio Solutions API**, backend desenvolvido em **ASP.NET Core (.NET 10)** para suporte ao aplicativo móvel Android nativo de fisioterapia preventiva, cinesioterapia laboral e orientações ergonômicas.

| Propriedade | Especificação Técnica |
| :--- | :--- |
| **Projeto** | Fisio Solutions API (`Fisio_Solutions_API`) |
| **Plataforma / Runtime** | .NET 10 (`net10.0`) / ASP.NET Core Web API |
| **ORM** | Entity Framework Core 10 (`Microsoft.EntityFrameworkCore.Sqlite` 10.0.12) |
| **SGBD** | SQLite 3 (`fisiosolutions.db`) |
| **Abordagem de Mapeamento** | Code-First via Fluent API (`AppDbContext`) + Bootstrap/Seed (`DbInitializer`) |
| **Padrão de Chaves Primárias** | Chaves substitutas inteiras auto-incrementais (`INTEGER PRIMARY KEY AUTOINCREMENT`) |
| **Codificação Temporal** | UTC em formato ISO-8601 armazenado como `TEXT` no SQLite (`DateTime` no .NET) |

---

## 2. Diagrama Entidade-Relacionamento (DER / MER)

O diagrama abaixo representa as tabelas físicas do banco de dados, suas colunas, tipos físicos/lógicos, chaves primárias (`PK`), chaves estrangeiras (`FK`), restrições de unicidade (`UK`) e cardinalidades.

```mermaid
erDiagram
    Users ||--o{ Listas_Exercicios : "possui (0..N playlists)"
    Listas_Exercicios ||--o{ Lista_Exercicio_Itens : "contem (1:N)"
    Exercicios ||--o{ Lista_Exercicio_Itens : "referenciado em (1:N)"

    Users {
        INTEGER Id PK "AUTOINCREMENT, NOT NULL"
        TEXT FullName "VARCHAR(200), NOT NULL"
        TEXT BirthDate "VARCHAR(20), NOT NULL"
        TEXT Email UK "VARCHAR(256), NOT NULL, UNIQUE"
        TEXT Profession "VARCHAR(150), NOT NULL"
        TEXT Role "VARCHAR(30), NOT NULL, DEFAULT 'cliente'"
        TEXT PasswordHash "TEXT, NOT NULL"
        TEXT PasswordSalt "TEXT, NOT NULL"
        TEXT CreatedAt "DATETIME (ISO-8601), NOT NULL"
        TEXT ResetToken "TEXT, NULL"
        TEXT ResetTokenExpires "DATETIME (ISO-8601), NULL"
        TEXT GoogleId "TEXT, NULL"
    }

    Exercicios {
        INTEGER Id PK "AUTOINCREMENT, NOT NULL"
        TEXT Titulo "VARCHAR(200), NOT NULL"
        TEXT RegiaoCorpo "VARCHAR(50), NOT NULL"
        TEXT Objetivo "VARCHAR(50), NOT NULL (EF) / NULL (DDL legado)"
        TEXT DescricaoPassoAPasso "TEXT, NOT NULL (EF) / NULL (DDL legado)"
        TEXT ImagemIlustracaoUrl "TEXT, NOT NULL (EF) / NULL (DDL legado)"
        TEXT VideoUrl "VARCHAR(500), NULL"
        TEXT RepeticaoSugerida "TEXT, NOT NULL (EF) / NULL (DDL legado)"
        INTEGER DuracaoSegundos "INT, NOT NULL, DEFAULT 30"
        INTEGER Ativo "BOOLEAN (0/1), NOT NULL, DEFAULT 1"
    }

    Listas_Exercicios {
        INTEGER Id PK "AUTOINCREMENT, NOT NULL"
        INTEGER UsuarioId FK "INT, NOT NULL -> Users(Id)"
        TEXT NomeLista "VARCHAR(150), NOT NULL"
        TEXT Categoria "VARCHAR(50), NULL"
        TEXT CreatedAt "DATETIME (ISO-8601), NOT NULL"
    }

    Lista_Exercicio_Itens {
        INTEGER Id PK "AUTOINCREMENT, NOT NULL"
        INTEGER ListaId FK "INT, NOT NULL -> Listas_Exercicios(Id)"
        INTEGER ExercicioId FK "INT, NOT NULL -> Exercicios(Id)"
        INTEGER OrdemPosicao "INT, NOT NULL"
    }

    Dicas_Ergonomia {
        INTEGER Id PK "AUTOINCREMENT, NOT NULL"
        TEXT Titulo "VARCHAR(250), NOT NULL"
        TEXT Categoria "VARCHAR(100), NOT NULL, DEFAULT 'Escritorio'"
        TEXT Conteudo "TEXT, NOT NULL"
        TEXT ImagemIlustracaoUrl "VARCHAR(300), NULL"
        INTEGER Ativo "BOOLEAN (0/1), NOT NULL, DEFAULT 1"
        TEXT CreatedAt "DATETIME (ISO-8601), NOT NULL"
    }
```

> **Nota sobre entidades em memória:** Objetos auxiliares de domínio como `ListaExerciciosMemento` e `ListaExercicioItemSnapshot` (implementação do padrão comportamental *GoF Memento* para a funcionalidade de *Undo/Desfazer* em `ListasController`) operam exclusivamente em memória via `ListaExerciciosCaretaker` (`IMemoryCache`) e **não geram tabelas persistidas** no esquema relacional.

---

## 3. Esquema Relacional (Notação Textual Formal)

 Na notação relacional abaixo, **negrito sublinhado** (`PK`) identifica chaves primárias, *itálico* (`FK`) identifica chaves estrangeiras e `UK` indica chaves candidatas/únicas:

1. **Users** (<ins>**Id**</ins>, FullName, BirthDate, Email `[UK]`, Profession, Role, PasswordHash, PasswordSalt, CreatedAt, ResetToken, ResetTokenExpires, GoogleId)
2. **Exercicios** (<ins>**Id**</ins>, Titulo, RegiaoCorpo, Objetivo, DescricaoPassoAPasso, ImagemIlustracaoUrl, VideoUrl, RepeticaoSugerida, DuracaoSegundos, Ativo)
3. **Listas_Exercicios** (<ins>**Id**</ins>, *UsuarioId*, NomeLista, Categoria, CreatedAt)
   - *UsuarioId* referencia **Users** (<ins>**Id**</ins>) — `ON DELETE CASCADE`
4. **Lista_Exercicio_Itens** (<ins>**Id**</ins>, *ListaId*, *ExercicioId*, OrdemPosicao)
   - *ListaId* referencia **Listas_Exercicios** (<ins>**Id**</ins>) — `ON DELETE CASCADE`
   - *ExercicioId* referencia **Exercicios** (<ins>**Id**</ins>) — `ON DELETE RESTRICT`
5. **Dicas_Ergonomia** (<ins>**Id**</ins>, Titulo, Categoria, Conteudo, ImagemIlustracaoUrl, Ativo, CreatedAt)

---

## 4. Dicionário de Dados

### 4.1. Tabela `Users`
- **Entidade de Domínio:** `Fisio_Solutions_API.Models.User`
- ** Finalidade:** Armazena os dados cadastrais, perfil ocupacional, credenciais criptográficas (PBKDF2 SHA-256 + Salt), vínculo OAuth com Google e tokens temporários de recuperação de senha dos usuários/pacientes.

| Coluna | Tipo Lógico (.NET / EF) | Tipo Físico (SQLite) | Tam. Máx. | Nulo? | Valor Padrão | Restrições / Índices | Descrição |
| :--- | :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| `Id` | `int` | `INTEGER` | — | Não | Auto-incremento | `PK_Users` (`PRIMARY KEY`) | Identificador único do usuário. |
| `FullName` | `string` | `TEXT` | 200 | Não | `""` | `NOT NULL` | Nome completo do usuário. |
| `BirthDate` | `string` | `TEXT` | 20 | Não | `""` | `NOT NULL` | Data de nascimento formatada como texto (ex.: `dd/MM/yyyy`). |
| `Email` | `string` | `TEXT` | 256 | Não | — | `NOT NULL`, `UNIQUE` (`IX_Users_Email`) | Endereço de e-mail normalizado em minúsculas; login principal. |
| `Profession` | `string` | `TEXT` | 150 | Não | `""` | `NOT NULL` | Profissão/ocupação do usuário (usada para construir a playlist inicial `"Playlist para [Profissão]"` via IA). |
| `Role` | `string` | `TEXT` | 30 | Não | `'cliente'` | `NOT NULL`, `DEFAULT 'cliente'` | Papel de autorização do usuário (`"cliente"` ou `"admin"`). |
| `PasswordHash` | `string` | `TEXT` | Livre | Não | — | `NOT NULL` | Hash criptográfico da senha (PBKDF2-SHA256 em Base64). |
| `PasswordSalt` | `string` | `TEXT` | Livre | Não | `""` | `NOT NULL` | Salt criptográfico individual utilizado na derivação da senha. |
| `CreatedAt` | `DateTime` | `TEXT` | — | Não | `DateTime.UtcNow` | `NOT NULL` | Data e hora UTC de criação da conta (ISO-8601). |
| `ResetToken` | `string?` | `TEXT` | Livre | Sim | `NULL` | — | Token temporário gerado no fluxo "Esqueceu sua senha?". |
| `ResetTokenExpires` | `DateTime?` | `TEXT` | — | Sim | `NULL` | — | Data e hora UTC de expiração do `ResetToken` (validade de 1h). |
| `GoogleId` | `string?` | `TEXT` | Livre | Sim | `NULL` | — | Identificador único da conta Google para autenticação federada. |

---

### 4.2. Tabela `Exercicios`
- **Entidade de Domínio:** `Fisio_Solutions_API.Models.Exercicio`
- **Finalidade:** Catálogo mestre de exercícios fisioterapêuticos e laborais disponíveis na plataforma para consulta, recomendação por IA e salvamento nas listas dos usuários.

| Coluna | Tipo Lógico (.NET / EF) | Tipo Físico (SQLite) | Tam. Máx. | Nulo? | Valor Padrão | Restrições / Índices | Descrição |
| :--- | :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| `Id` | `int` | `INTEGER` | — | Não | Auto-incremento | `PK_Exercicios` (`PRIMARY KEY`) | Identificador único do exercício. |
| `Titulo` | `string` | `TEXT` | 200 | Não | — | `NOT NULL` | Nome/título do exercício (ex.: *"Cat-Cow (Gato e Vaca)"*). |
| `RegiaoCorpo` | `string` | `TEXT` | 50 | Não | — | `NOT NULL` | Região anatômica alvo (`"Coluna"`, `"Pescoço"`, `"Braços"`, `"Pernas"`). |
| `Objetivo` | `string` | `TEXT` | 50 | Não* | `""` | — | Finalidade terapêutica (`"alongamento"`, `"força"`). |
| `DescricaoPassoAPasso` | `string` | `TEXT` | Livre | Não* | `""` | — | Instruções detalhadas de execução passo a passo. |
| `ImagemIlustracaoUrl` | `string` | `TEXT` | Livre | Não* | `""` | — | Identificador de recurso visual ou URL da ilustração do exercício. |
| `VideoUrl` | `string?` | `TEXT` | 500 | Sim | `NULL` | — | URL de vídeo demonstrativo (ex.: link do YouTube). |
| `RepeticaoSugerida` | `string` | `TEXT` | Livre | Não* | `""` | — | Recomendação de séries/repetições ou tempo de sustentação. |
| `DuracaoSegundos` | `int` | `INTEGER` | — | Não | `30` | `NOT NULL`, `DEFAULT 30` | Tempo estimado de execução em segundos. |
| `Ativo` | `bool` | `INTEGER` | — | Não | `true` (`1`) | `NOT NULL`, `DEFAULT 1` | Flag de exclusão lógica/visibilidade no catálogo (`1` = ativo, `0` = inativo). |

*\*Observação técnica:* No modelo C# com `<Nullable>enable</Nullable>`, as propriedades `string` não anuláveis são mapeadas como `NOT NULL` pelo `EnsureCreated()` do EF Core, enquanto o script SQL de compatibilidade retroativa em `DbInitializer` permite `NULL` para bancos legados.

---

### 4.3. Tabela `Listas_Exercicios`
- **Entidade de Domínio:** `Fisio_Solutions_API.Models.ListaExercicios`
- **Finalidade:** Cabeçalho da lista personalizada de exercícios pertencente a um usuário. Atua também como *Originator* no padrão *Memento* para restauração de estado (*undo*).

| Coluna | Tipo Lógico (.NET / EF) | Tipo Físico (SQLite) | Tam. Máx. | Nulo? | Valor Padrão | Restrições / Índices | Descrição |
| :--- | :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| `Id` | `int` | `INTEGER` | — | Não | Auto-incremento | `PK_Listas_Exercicios` (`PRIMARY KEY`) | Identificador único da lista de exercícios. |
| `UsuarioId` | `int` | `INTEGER` | — | Não | — | `NOT NULL`, `FK -> Users(Id)` | Chave estrangeira do usuário proprietário da lista. |
| `NomeLista` | `string` | `TEXT` | 150 | Não | `"Minha Lista de Exercícios"` | `NOT NULL` | Nome descritivo atribuído à lista do usuário. |
| `Categoria` | `string?` | `TEXT` | 50 | Sim | `NULL` | — | Categoria opcional da lista (ex.: `"Coluna"`, `"Pescoço"`). |
| `CreatedAt` | `DateTime` | `TEXT` | — | Não | `DateTime.UtcNow` | `NOT NULL` | Data e hora UTC de criação da lista (ISO-8601). |

---

### 4.4. Tabela `Lista_Exercicio_Itens`
- **Entidade de Domínio:** `Fisio_Solutions_API.Models.ListaExercicioItem`
- **Finalidade:** Tabela associativa que resolve o relacionamento muitos-para-muitos (`N:N`) entre `Listas_Exercicios` e `Exercicios`, enriquecida com o atributo de ordenação posicional (`OrdemPosicao`).

| Coluna | Tipo Lógico (.NET / EF) | Tipo Físico (SQLite) | Tam. Máx. | Nulo? | Valor Padrão | Restrições / Índices | Descrição |
| :--- | :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| `Id` | `int` | `INTEGER` | — | Não | Auto-incremento | `PK_Lista_Exercicio_Itens` (`PRIMARY KEY`) | Identificador único do item associado na lista. |
| `ListaId` | `int` | `INTEGER` | — | Não | — | `NOT NULL`, `FK -> Listas_Exercicios(Id)` | Chave estrangeira para a lista de exercícios pai. |
| `ExercicioId` | `int` | `INTEGER` | — | Não | — | `NOT NULL`, `FK -> Exercicios(Id)` | Chave estrangeira para o exercício salvo. |
| `OrdemPosicao` | `int` | `INTEGER` | — | Não | — | `NOT NULL` | Ordem sequencial (1, 2, 3...) de exibição/execução do exercício na lista. |

---

### 4.5. Tabela `Dicas_Ergonomia`
- **Entidade de Domínio:** `Fisio_Solutions_API.Models.DicaErgonomia`
- **Finalidade:** Repositório de conteúdos educativos e orientações práticas de ergonomia laboral (pré-cadastradas via *seed*, cadastradas manualmente via API ou geradas sob demanda via IA Gemini).

| Coluna | Tipo Lógico (.NET / EF) | Tipo Físico (SQLite) | Tam. Máx. | Nulo? | Valor Padrão | Restrições / Índices | Descrição |
| :--- | :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| `Id` | `int` | `INTEGER` | — | Não | Auto-incremento | `PK_Dicas_Ergonomia` (`PRIMARY KEY`) | Identificador único da dica de ergonomia. |
| `Titulo` | `string` | `TEXT` | 250 | Não | — | `NOT NULL` | Título principal da orientação ergonômica. |
| `Categoria` | `string` | `TEXT` | 100 | Não | `'Escritório'` | `NOT NULL`, `DEFAULT 'Escritório'` | Classificação ocupacional (`"Escritório"` ou `"Trabalho Pesado"`). |
| `Conteudo` | `string` | `TEXT` | Livre | Não | — | `NOT NULL` | Texto completo com explicação biomecânica e recomendações numeradas. |
| `ImagemIlustracaoUrl` | `string?` | `TEXT` | 300 | Sim | `'ergonomia_escritorio'` | — | Identificador do banner ilustrativo (`"ergonomia_escritorio"` ou `"ergonomia_trabalho_pesado"`). |
| `Ativo` | `bool` | `INTEGER` | — | Não | `true` (`1`) | `NOT NULL`, `DEFAULT 1` | Indica se a dica está ativa para listagem (`1` = ativa, `0` = inativa). |
| `CreatedAt` | `DateTime` | `TEXT` | — | Não | `DateTime.UtcNow` | `NOT NULL` | Data e hora UTC do registro da dica (ISO-8601). |

---

## 5. Relacionamentos, Cardinalidades e Integridade Referencial

| Nome da Constraint (FK) | Tabela Origem (Filha) | Tabela Destino (Pai) | Cardinalidade | Ação `ON DELETE` | Justificativa de Integridade |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `FK_Listas_Exercicios_Users_UsuarioId` | `Listas_Exercicios.UsuarioId` | `Users.Id` | `N:1` *(0..N playlists por usuário)* | `CASCADE` | Caso um usuário seja removido, todas as suas playlists personalizadas são excluídas automaticamente. Um usuário `cliente` recebe ao criar a conta uma playlist inicial gerada por IA (`"Playlist para [Profissão]"`) e pode possuir `0` ou muitas playlists. |
| `FK_Lista_Exercicio_Itens_Listas_Exercicios_ListaId` | `Lista_Exercicio_Itens.ListaId` | `Listas_Exercicios.Id` | `N:1` | `CASCADE` | Relação de composição (todo-parte): ao excluir uma lista de exercícios, todos os seus itens vinculados são removidos em cascata. |
| `FK_Lista_Exercicio_Itens_Exercicios_ExercicioId` | `Lista_Exercicio_Itens.ExercicioId` | `Exercicios.Id` | `N:1` | `RESTRICT` | Impede a exclusão física acidental de um exercício do catálogo mestre caso ele esteja referenciado na lista de algum usuário (privilegiando a inativação lógica via `Ativo = 0`). |

> **Entidade Independente (`Dicas_Ergonomia`):** A tabela `Dicas_Ergonomia` não possui chaves estrangeiras diretas para `Users`. Quando uma dica personalizada é gerada por IA (`POST /api/dicas-ergonomia/gerar-ia`), o atributo `Users.Profession` é lido apenas em tempo de execução para compor o prompt da IA, e a dica resultante passa a integrar o acervo global compartilhado da plataforma.

---

## 6. Índices e Restrições de Domínio

### 6.1. Índices Físicos e recomendados
- **Chaves Primárias (`PK_*`):** Todas as cinco tabelas possuem índice *B-Tree* implícito (`rowid`) sobre a coluna `Id` (`INTEGER PRIMARY KEY AUTOINCREMENT`).
- **Índice Único (`IX_Users_Email`):** Criado explicitamente via Fluent API (`entity.HasIndex(u => u.Email).IsUnique()`) na tabela `Users`, garantindo unicidade de e-mail no nível do SGBD.
- **Índices de Chaves Estrangeiras (EF Core):** Quando o banco é gerado do zero via `EnsureCreated()`, o EF Core cria automaticamente os índices não-únicos:
  - `IX_Listas_Exercicios_UsuarioId` em `Listas_Exercicios (UsuarioId)`
  - `IX_Lista_Exercicio_Itens_ListaId` em `Lista_Exercicio_Itens (ListaId)`
  - `IX_Lista_Exercicio_Itens_ExercicioId` em `Lista_Exercicio_Itens (ExercicioId)`

### 6.2. Regras de Negócio Aplicadas na Camada de Aplicação
Além das restrições estruturais do banco, a aplicação impõe as seguintes invariantes sobre os dados persistidos:
1. **Não duplicidade de exercício na mesma playlist:** `ListasController.AdicionarExercicio` exige o `PlaylistId` de destino e verifica se o par `(ListaId, ExercicioId)` já existe antes de inserir em `Lista_Exercicio_Itens`, evitando duplicatas dentro da mesma playlist (mas permitindo que o mesmo exercício faça parte de múltiplas playlists distintas do usuário).
2. **Controle de acesso baseado em papéis (`Role`):** Usuários `cliente` acessam listagem de exercícios/dicas e o CRUD de suas próprias playlists, enquanto usuários `admin` possuem permissão exclusiva (`[Authorize(Roles = "admin")]`) para o CRUD do catálogo de `Exercicios` e `Dicas_Ergonomia`.
3. **Playlist inicial por profissão via IA:** No registro de novos clientes, `AuthController` gera automaticamente a playlist `"Playlist para [Profissão]"` populada com exercícios selecionados pela API Gemini (ou fallback semântico ocupacional).
4. **Normalização de e-mail:** `AuthController` aplica `Trim().ToLowerInvariant()` antes de consultar ou persistir `Users.Email`.
5. **Domínio controlado de categorias ergonômicas:** A classe `CategoriasErgonomia` restringe e normaliza os valores de `Dicas_Ergonomia.Categoria` exclusivamente para `"Escritório"` ou `"Trabalho Pesado"`, vinculando automaticamente a ilustração padrão correspondente (`"ergonomia_escritorio"` ou `"ergonomia_trabalho_pesado"`).
6. **Domínio funcional de exercícios:** Os exercícios catalogados organizam-se nas regiões `"Coluna"`, `"Pescoço"`, `"Braços"` e `"Pernas"`, com objetivos `"alongamento"` e `"força"`.

---

## 7. Avaliação de Normalização

O esquema relacional encontra-se aderente à **Terceira Forma Normal (3FN)**:

- **Primeira Forma Normal (1FN):** Todos os atributos armazenam valores atômicos e escalares (não há grupos repetitivos, arrays serializados ou listas multivaloradas em colunas; a repetição de exercícios por lista foi devidamente decomposta na tabela `Lista_Exercicio_Itens`).
- **Segunda Forma Normal (2FN):** Todas as tabelas utilizam chaves primárias simples (`Id`), eliminando qualquer possibilidade de dependência funcional parcial em relação a partes de uma chave composta.
- **Terceira Forma Normal (3FN):** Não há dependências transitivas entre atributos não-chave em `Users`, `Exercicios`, `Listas_Exercicios` e `Lista_Exercicio_Itens`.
  - *Nota de projeto em `Dicas_Ergonomia`:* O campo `ImagemIlustracaoUrl` possui correlação padrão com `Categoria`, porém é mantido como coluna própria anulável/sobrescritível para permitir que dicas específicas utilizem ilustrações customizadas sem alterar a categoria.

---

## 8. Script DDL Completo (SQLite)

Abaixo encontra-se o script DDL consolidado correspondente à estrutura física completa do banco `fisiosolutions.db`:

```sql
PRAGMA foreign_keys = ON;

-- 1. Tabela de Usuários
CREATE TABLE IF NOT EXISTS "Users" (
    "Id"                INTEGER NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY AUTOINCREMENT,
    "FullName"          TEXT    NOT NULL,
    "BirthDate"         TEXT    NOT NULL,
    "Email"             TEXT    NOT NULL,
    "Profession"        TEXT    NOT NULL,
    "Role"              TEXT    NOT NULL DEFAULT 'cliente',
    "PasswordHash"      TEXT    NOT NULL,
    "PasswordSalt"      TEXT    NOT NULL,
    "CreatedAt"         TEXT    NOT NULL,
    "ResetToken"        TEXT    NULL,
    "ResetTokenExpires" TEXT    NULL,
    "GoogleId"          TEXT    NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email"
    ON "Users" ("Email");

-- 2. Tabela de Catálogo de Exercícios
CREATE TABLE IF NOT EXISTS "Exercicios" (
    "Id"                   INTEGER NOT NULL CONSTRAINT "PK_Exercicios" PRIMARY KEY AUTOINCREMENT,
    "Titulo"               TEXT    NOT NULL,
    "RegiaoCorpo"          TEXT    NOT NULL,
    "Objetivo"             TEXT    NULL,
    "DescricaoPassoAPasso" TEXT    NULL,
    "ImagemIlustracaoUrl"  TEXT    NULL,
    "VideoUrl"             TEXT    NULL,
    "RepeticaoSugerida"    TEXT    NULL,
    "DuracaoSegundos"      INTEGER NOT NULL DEFAULT 30,
    "Ativo"                INTEGER NOT NULL DEFAULT 1
);

-- 3. Tabela de Listas de Exercícios por Usuário
CREATE TABLE IF NOT EXISTS "Listas_Exercicios" (
    "Id"        INTEGER NOT NULL CONSTRAINT "PK_Listas_Exercicios" PRIMARY KEY AUTOINCREMENT,
    "UsuarioId" INTEGER NOT NULL,
    "NomeLista" TEXT    NOT NULL,
    "Categoria" TEXT    NULL,
    "CreatedAt" TEXT    NOT NULL,
    CONSTRAINT "FK_Listas_Exercicios_Users_UsuarioId"
        FOREIGN KEY ("UsuarioId") REFERENCES "Users" ("Id") ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS "IX_Listas_Exercicios_UsuarioId"
    ON "Listas_Exercicios" ("UsuarioId");

-- 4. Tabela Associativa de Itens da Lista de Exercícios
CREATE TABLE IF NOT EXISTS "Lista_Exercicio_Itens" (
    "Id"           INTEGER NOT NULL CONSTRAINT "PK_Lista_Exercicio_Itens" PRIMARY KEY AUTOINCREMENT,
    "ListaId"      INTEGER NOT NULL,
    "ExercicioId"  INTEGER NOT NULL,
    "OrdemPosicao" INTEGER NOT NULL,
    CONSTRAINT "FK_Lista_Exercicio_Itens_Listas_Exercicios_ListaId"
        FOREIGN KEY ("ListaId") REFERENCES "Listas_Exercicios" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_Lista_Exercicio_Itens_Exercicios_ExercicioId"
        FOREIGN KEY ("ExercicioId") REFERENCES "Exercicios" ("Id") ON DELETE RESTRICT
);

CREATE INDEX IF NOT EXISTS "IX_Lista_Exercicio_Itens_ListaId"
    ON "Lista_Exercicio_Itens" ("ListaId");

CREATE INDEX IF NOT EXISTS "IX_Lista_Exercicio_Itens_ExercicioId"
    ON "Lista_Exercicio_Itens" ("ExercicioId");

-- 5. Tabela de Dicas de Ergonomia
CREATE TABLE IF NOT EXISTS "Dicas_Ergonomia" (
    "Id"                  INTEGER NOT NULL CONSTRAINT "PK_Dicas_Ergonomia" PRIMARY KEY AUTOINCREMENT,
    "Titulo"              TEXT    NOT NULL,
    "Categoria"           TEXT    NOT NULL DEFAULT 'Escritório',
    "Conteudo"            TEXT    NOT NULL,
    "ImagemIlustracaoUrl" TEXT    NULL,
    "Ativo"               INTEGER NOT NULL DEFAULT 1,
    "CreatedAt"           TEXT    NOT NULL
);
```

---

## 9. Carga Inicial de Dados (Data Seeding)

Na inicialização da aplicação (`Program.cs` -> `DbInitializer.Initialize`), o sistema executa de forma idempotente o provisionamento do esquema e a carga inicial de dados:

- **`Users` (1 administrador inicial):**
  - Conta padrão `admin@fisiosolutions.com` com papel `admin` provisionada de forma idempotente para gerenciamento do catálogo.
- **`Exercicios` (17 registros iniciais):**
  - **Coluna (5):** *Cat-Cow (Gato e Vaca)*, *Ponte Pélvica (Glute Bridge)*, *Abraço de Joelhos no Peito*, *Exercício do Super-Homem*, *Rotação de Tronco Deitado*.
  - **Pescoço (4):** *Inclinação Lateral do Pescoço*, *Retração Cervical (Queixo Duplo)*, *Rotação Cervical Suave*, *Alongamento Flexor Anterior*.
  - **Braços (4):** *Alongamento de Flexores do Punho*, *Alongamento de Tríceps sobre a Cabeça*, *Alongamento Cruzado de Ombro*, *Rotação de Punhos e Antebraço*.
  - **Pernas (4):** *Alongamento de Isquiotibiais*, *Alongamento de Panturrilha na Parede*, *Alongamento de Quadríceps em Pé*, *Elevação de Calcanhares*.
- **`Dicas_Ergonomia` (10 registros iniciais):**
  - **Escritório (5):** Altura/distância do monitor, ajuste da cadeira, teclado/mouse (prevenção LER/DORT), regra 20-20-20 e pausas ativas.
  - **Trabalho Pesado (5):** Levantamento manual de cargas, auxílios mecânicos/transporte em equipe, postura agachada/acima dos ombros, recuperação muscular/hidratação e trabalho em pé prolongado/EPI.

