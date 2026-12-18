# RapidWiki

A RapidWiki é a wiki interna da Rapid Fibra para reunir conhecimento de trabalho, documentar procedimentos e compartilhar arquivos por departamento.

- Consulte procedimentos publicados, com busca e navegação por departamento.
- Edite conteúdo com formatação, imagens e tabelas. Salve rascunhos de revisões sem substituir a versão publicada.
- Recupere o acesso por e-mail com um link temporário de redefinição de senha.
- Crie mapas mentais e diagramas por departamento, edite em tempo real e exporte em PNG ou PDF.
- Envie, liste e baixe arquivos associados a departamentos.
- Gerencie usuários, perfis de acesso e departamentos no painel administrativo.
- Consulte o mural de avisos e publique ou agende comunicados para equipes e pessoas. [Mural de avisos](docs/frontend.md#mural-de-avisos)
- Registre e acompanhe mudanças (GMUD) com ambientes afetados, protocolos IXC, links de documentação, riscos, plano, executores, validadores que dão o OK antes e comentam depois da execução, aprovação de gerente na emergencial e ocorrências após a conclusão. Veja [GMUD](docs/gmud.md).

## Stack e arquitetura

| Projeto | Tecnologias principais | Estrutura |
| --- | --- | --- |
| [Backend](RapidWiki.Backend/) | C#, .NET 10, ASP.NET Core, MediatR 14, EF Core 9, Pomelo/MySQL, ASP.NET Core Identity e xUnit | Solução `RapidWiki.sln` com Api, Application, Domain, Infrastructure e Tests |
| [Frontend](RapidWiki.Frontend/) | React 19, TypeScript 6, Vite 8, React Router 7, Axios e Tiptap 3 | SPA em `src/`, recursos em `public/` e testes em `tests/` |
| [Documentação](docs/) | Markdown e Mermaid | Guias técnicos, operacionais e de colaboração |

O React consome a API HTTP em `/app/v1`. A API autentica por cookie, delega casos de uso à camada Application e usa a Infrastructure para acessar o MySQL e armazenar imagens e arquivos em disco. Consulte o [diagrama de arquitetura](docs/architecture.md).

## Execução local

Use o SDK .NET 10, Node.js 22.18+ da linha 22 ou Node.js 24 LTS, npm e um banco MySQL de desenvolvimento dedicado. Prepare o `appsettings.Development.json` com base no [modelo versionado](RapidWiki.Backend/RapidWiki.Api/appsettings.Development.Example.json). A API aplica migrations e executa o seed ao iniciar, então confira o banco de destino antes de rodar.

Inicie a API em um terminal na raiz do monorepo.

```powershell
dotnet run --project ./RapidWiki.Backend/RapidWiki.Api/RapidWiki.Api.csproj --launch-profile http
```

Configure `VITE_API_URL=http://localhost:8018/app/v1` em `RapidWiki.Frontend/.env.local` e inicie o Vite em outro terminal.

```powershell
cd RapidWiki.Frontend
npm ci
npm run dev -- --port 5173 --strictPort
```

Abra `http://localhost:5173`. Veja [Configuração do ambiente](docs/development.md) para os campos obrigatórios e a explicação sobre a porta da API.

## Documentação técnica

| Área | Guias |
| --- | --- |
| Estrutura e implementação | [Arquitetura](docs/architecture.md) · [Backend](docs/backend.md) · [Frontend](docs/frontend.md) |
| Contratos e dados | [API](docs/api.md) · [Autenticação](docs/authentication.md) · [Banco de dados](docs/database.md) |
| Recuperação de senha | [Fluxo e segurança](docs/authentication.md#recuperação-de-senha) · [SMTP e chaves em produção](docs/deployment.md#recuperação-de-senha-em-produção) |
| Mapas mentais | [Editor, colaboração e exportação](docs/mind-maps.md) |
| Processos | [GMUD](docs/gmud.md) |
| Trabalho no monorepo | [Desenvolvimento](docs/development.md) · [Publicação](docs/deployment.md) · [Contribuição](docs/contributing.md) |

## Contribuição

Siga o [fluxo oficial de desenvolvimento](docs/contributing.md) para criar uma worktree por tarefa a partir da `dev` atualizada e submeter as mudanças à revisão por Pull Request.

## Desenvolvimento assistido por IA

Abra o agente na raiz da worktree da tarefa e descreva o objetivo, os limites e o que deve ser validado.

- **OpenAI Codex** — Use o [AGENTS.md da raiz](AGENTS.md) e as instruções do [backend](RapidWiki.Backend/AGENTS.md) ou [frontend](RapidWiki.Frontend/AGENTS.md).
- **Claude Code** — O [CLAUDE.md](CLAUDE.md) importa o guia da raiz e indica quando consultar as instruções específicas.
- **Outros agentes** — Se a ferramenta não carregar `AGENTS.md` automaticamente, indique o arquivo da raiz e o do projeto envolvido no pedido.

O desenvolvedor revisa as mudanças, os contratos afetados, a segurança e os resultados das verificações antes de integrar o trabalho.
