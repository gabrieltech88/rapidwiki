# AGENTS.md — RapidWiki

## Contexto do projeto

A RapidWiki é a wiki interna da Rapid Fibra para conhecimento, procedimentos e arquivos por departamento. O proprietário define regras de negócio, requisitos e prioridades, aprova mudanças arquiteturais relevantes e revisa as implementações.

| Caminho | Responsabilidade |
| --- | --- |
| [RapidWiki.Backend/](RapidWiki.Backend/) | API ASP.NET Core em .NET 10, casos de uso com MediatR, entidades de domínio e infraestrutura de Identity, EF Core/MySQL e armazenamento |
| [RapidWiki.Frontend/](RapidWiki.Frontend/) | SPA React e TypeScript com Vite, React Router, Axios e editor Tiptap |
| [docs/](docs/) | Referência técnica, de desenvolvimento e de publicação |

## Documentação de referência

Leia o `AGENTS.md` do [backend](RapidWiki.Backend/AGENTS.md) ou do [frontend](RapidWiki.Frontend/AGENTS.md) antes de trabalhar nesses projetos. Consulte apenas os guias pertinentes à tarefa.

| Tarefa | Guia |
| --- | --- |
| Arquitetura e dependências entre camadas | [Arquitetura](docs/architecture.md) |
| Casos de uso e serviços .NET | [Backend](docs/backend.md) |
| Páginas, componentes ou editor | [Frontend](docs/frontend.md) |
| Persistência, entidades ou migrations | [Banco de dados](docs/database.md) |
| Gestão de mudanças (GMUD) | [GMUD](docs/gmud.md) |
| Endpoints e contratos | [API](docs/api.md) |
| Login, sessão ou permissões | [Autenticação](docs/authentication.md) |
| Ambiente local | [Desenvolvimento](docs/development.md) |
| Artefatos e produção | [Publicação](docs/deployment.md) |
| Git e revisão | [Contribuição](docs/contributing.md) |

## Fluxo de trabalho

1. Identifique o objetivo, os critérios de aceitação e as dependências da issue. Respeite a ordem definida por essas dependências.
2. Verifique a branch, o estado do Git e as instruções aplicáveis.
3. Investigue o fluxo no código e identifique as camadas e os contratos afetados. Para API e consumo HTTP, leia os dois projetos.
4. Implemente exclusivamente o escopo da issue atribuída, seguindo a arquitetura e os padrões existentes.
5. Revise as mudanças, corrija regressões introduzidas e execute verificações proporcionais.
6. Atualize os guias pertinentes quando mudar comportamento, arquitetura, contratos ou procedimentos.

## Diretrizes de engenharia

- Preserve os limites entre camadas. Reutilize abstrações, serviços e componentes quando servirem ao caso.
- Priorize soluções simples, completas e legíveis. Evite duplicação, abstrações prematuras e padrões novos sem justificativa.
- Justifique dependências novas e obtenha autorização para substituir tecnologias ou bibliotecas adotadas.
- Confira consumidores de endpoints e DTOs. Trate mudanças de contrato como parte explícita da tarefa.
- Investigue a causa raiz antes de corrigir. Explique as limitações de soluções paliativas e preserve as regras de negócio comprovadas pelo projeto.

## Autonomia e escopo

- Prossiga com decisões reversíveis quando o objetivo estiver claro. Peça esclarecimento diante de uma decisão relevante de negócio ou arquitetura sem respaldo no contexto.
- Mantenha funcionalidades adicionais e refatorações paralelas fora da tarefa.
- Obtenha autorização antes de operações destrutivas ou mudanças irreversíveis.

## Git e colaboração

- Siga o [fluxo oficial de desenvolvimento](docs/contributing.md). Use uma branch e uma worktree independentes por tarefa paralela a partir da `dev` atualizada. Submeta as mudanças à revisão do mantenedor. Não realize merge automaticamente.
- Trocar ou criar branches, criar commits, fazer push, abrir PRs e efetuar merges exigem solicitação ou autorização.
- Preserve alterações locais, inclusive arquivos ainda não rastreados. Preserve o histórico e evite operações destrutivas. Force push é proibido.

## Segurança e produção

- Proteja credenciais, arquivos de configuração sensíveis e dados internos. Use exemplos fictícios e mantenha segredos fora do Git.
- Preserve a segurança, a integridade dos dados e os controles de autenticação e autorização, inclusive filtros de acesso na API.
- Não faça deploy em produção durante a execução das issues. Acesso, modificações e migrations em produção exigem autorização explícita. Mantenha configurações operacionais sensíveis fora de alterações que não as envolvam.
- Revise migrations concorrentes do EF Core, conferindo a ordem de aplicação e o snapshot do modelo antes da integração.

## Testes e validações

- Execute os builds, lint e testes pertinentes ao escopo. Priorize regressões ao corrigir bugs e preserve o propósito dos testes.
- Evite repetir verificações sem necessidade ou criar suítes amplas por iniciativa própria.
- Para tarefas documentais, valide referências, exemplos e sintaxe.

## Relatório de conclusão

Ao concluir qualquer tarefa, inclua os itens abaixo em um relatório em português.

- Resumo da implementação e arquivos criados ou modificados.
- Decisões técnicas e justificativas, com a causa raiz dos bugs corrigidos.
- Testes executados, resultados e critérios de aceitação atendidos.
- Riscos, limitações, pendências e possíveis conflitos com outras sessões.
