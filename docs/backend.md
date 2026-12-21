# Backend

## Solução e dependências

A [solução .NET](../RapidWiki.Backend/RapidWiki.sln) tem cinco projetos com target `net10.0`: quatro da aplicação e o projeto de testes. A API usa ASP.NET Core e `Microsoft.AspNetCore.OpenApi` 10.0.11. A Application usa MediatR 14.2.0 e AutoMapper 16.3.0. A Infrastructure usa EF Core e a integração do Identity com EF na versão 9.0.19, além do Pomelo 9.0.0 e do MySqlConnector 2.6.2 para MySQL. A geração de PDF usa QuestPDF 2026.6.0, Markdig 1.6.0 e AngleSharp 1.11.1. Os testes usam xUnit 2.9.3, xunit.runner.visualstudio 3.1.4 e Microsoft.NET.Test.Sdk 17.14.1. A direção das referências está em [Arquitetura](architecture.md).

## Composição e responsabilidades

- [Api](../RapidWiki.Backend/RapidWiki.Api/) concentra controllers com prefixo `/app/v1`. `Program.cs` configura MediatR, AutoMapper, JSON, CORS, Identity por meio de `AddInfrastructure` e o pipeline HTTP. `CurrentUser` adapta as claims do ASP.NET Core para `ICurrentUser`.
- [Application](../RapidWiki.Backend/RapidWiki.Application/) agrupa casos de uso por área, como `Auth/`, `Usuario/`, `Departamento/`, `Procedimento/` e `Arquivo/`. Um `Request` descreve a operação e um `Handler` valida e coordena o caso de uso. DTOs e mapeamentos comuns ficam em `Common/`. As interfaces de repositórios, identidade e armazenamento ficam sob `Abstractions/`.
- [Domain](../RapidWiki.Backend/RapidWiki.Domain/) contém as entidades e estados. Métodos como `Procedimento.Atualizar`, `ProcedimentoRascunho.Atualizar` e `Usuario.ConfirmarTrocaDeSenha` centralizam a atualização dos respectivos objetos.
- [Infrastructure](../RapidWiki.Backend/RapidWiki.Infrastructure/) implementa as abstrações. `DependencyInjection.cs` registra serviços e repositórios com escopo de requisição. `RapidWikiDbContext` concentra mapeamentos e repositórios executam filtros, projeções e paginação. `UnitOfWork` salva alterações e oferece transações, usadas na criação e atualização de usuários e na troca de senha.

## Auditoria administrativa

A auditoria registra alterações autenticadas em roles e permissões, vínculos com roles e departamentos, status de contas, marca Gerente, departamentos, categorias de avisos e opções de ambiente e impacto da GMUD. A trilha guarda o ID do ator, a data UTC, a operação, o recurso e seus estados anterior e posterior. Um identificador agrupa as alterações gravadas no mesmo contexto da operação, inclusive quando o Identity chama `SaveChanges` várias vezes.

O contexto persiste os eventos junto com as alterações administrativas. A substituição de permissões também grava a trilha antes de confirmar a transação que executou a exclusão em lote. A exclusão de departamento carrega os vínculos de usuários antes de remover o departamento para registrar as revogações na mesma transação. Os eventos de vínculo guardam os IDs relacionados e representam inclusões e remoções individuais.

As projeções selecionam apenas campos administrativos e excluem e-mail, telefone, senhas, hashes, tokens e demais dados de autenticação. Alterações sem efeito nos campos auditados, seed e migrations ficam fora da trilha. Consulte a [persistência](database.md#auditoria-administrativa).

## Observabilidade da API

O middleware de logging registra a agregação depois de obter o status final e o template da rota. Caminhos sem correspondência compartilham `(sem rota)`. O painel fica fora das contagens de tráfego. GET e CONNECT de transporte SignalR entram no volume e nos status na conclusão da requisição, com duração excluída da média e do p95. A negociação HTTP mantém a duração.

A API mantém 288 blocos de cinco minutos por instância. A janela usa o bloco atual e até 11 ou 287 anteriores, com cobertura limitada ao tempo de execução. Cada bloco comporta até 128 combinações de método e rota e até 16 códigos por combinação, incluindo os respectivos agrupamentos de excedentes. O histograma usa faixas fixas de latência para estimar o p95. A série temporal combina os histogramas dos endpoints em cada bloco e calcula as médias de CPU e RAM com as amostras já agregadas. O histórico reinicia com o processo.

Um worker amostra CPU e working set do processo a cada 30 segundos. A CPU é normalizada pelos processadores disponíveis e a primeira amostra ainda não tem intervalo para calcular CPU. A mesma rotina verifica o MySQL com `SELECT 1` e solicita cancelamento após três segundos. O painel lê a última amostra e as médias da janela, mantendo a consulta de saúde fora do fluxo HTTP. A [API de saúde](api.md#saúde-da-api) exige a role `Admin`.

## GMUD

A entidade `Gmud` concentra o fluxo de status da gestão de mudanças. As regras de validação ficam em `RapidWiki.Domain/Gmuds/GmudRegras.cs`, uma função por regra, e são aplicadas pelos próprios métodos de transição da entidade. Uma regra em erro gera `GmudRegraException` com a lista de regras avaliadas. Status ou dados incompatíveis geram `GmudOperacaoInvalidaException`, e um usuário sem vínculo com a operação gera `UnauthorizedAccessException`. As operações que dependem de quem age (validar, comentar, executar, aprovar a emergencial) recebem um `AtorGmud` com o id, o perfil `Editor`/`Admin` e a marca de gerente do usuário; quem valida e quem executa é definido pelos validadores, responsável técnico e executores apontados na GMUD. O processo completo está em [GMUD](gmud.md).

Os casos de uso ficam em `RapidWiki.Application/Gmud/`, um par Request e Handler por operação. Os handlers carregam a GMUD completa e chamam os métodos de transição do domínio. O `IGmudRepository` confirma as transições que dependem de decisões coletivas ou que reservam código em uma transação. As demais gravações usam o mesmo token de concorrência do agregado. O repositório converte conflito de versão ou de bloqueio em `ConflictException`, tratado como HTTP 409. `GmudSuporte` reúne o carregamento, a montagem do `AtorGmud` (perfil da sessão; marca **Gerente** do cadastro, lida a cada requisição), a conferência das pessoas (responsável técnico, executores, destinatários e responsáveis de passos ligados a contas ativas; validadores com permissão efetiva; gestores envolvidos ativos com role de nível `Gestor`) e a geração do próximo código no ano do fuso `America/Sao_Paulo`. Gestores envolvidos não são adicionados às listas operacionais, e o nível `Gestor` não substitui a marca **Gerente** da aprovação emergencial. `GmudMapper` monta o detalhe com as regras e as ações do usuário (`GmudAcoes`). O `GmudExceptionHandler` da API converte as exceções da GMUD em `400`, `404` e `422`.

A exclusão de departamento recusa com `ConflictException` (`409`) um departamento que aparece em ocorrência de GMUD, para preservar o histórico.

## Testes

O projeto `RapidWiki.Tests` usa xUnit para testes de domínio e integração, incluindo GMUD, autorização e categorias de avisos. Os testes de integração exigem `RAPIDWIKI_GMUD_TEST_MYSQL` com uma conexão de loopback e permissão para criar e excluir um schema de teste. Cada execução cria um schema exclusivo com prefixo `rapidwiki_gmud_test_` e aplica nele as migrations. Sem essa variável, somente os testes de integração são ignorados. Execute `dotnet test ./RapidWiki.Backend/RapidWiki.sln` na raiz do monorepo.

## Validação e erros

O binding usa controllers com `[ApiController]`. Os controllers também verificam dados de transporte, como arquivos vazios e limites de upload. Os handlers validam condições do caso de uso, como departamentos existentes e estados do procedimento. Identity valida operações de conta, inclusive mudança de senha. Para erros HTTP, consulte [API](api.md#erros-e-respostas-http). Ao verificar um contrato, confira a etapa que pode falhar e os handlers efetivamente registrados em `Program.cs`.

## Departamentos favoritos

Os handlers de favoritos usam `ICurrentUser` e o repositório de departamentos. A listagem e a inclusão reutilizam o filtro de acesso da listagem geral. Administradores têm acesso global e os demais perfis dependem dos vínculos em `UsuarioDepartamentos`. A remoção filtra pelo par usuário e departamento, inclusive após revogação de acesso.

A inclusão usa a unidade de trabalho e trata a violação da chave composta como sucesso, inclusive em requisições simultâneas. A remoção usa uma operação direta do EF Core pelo par de chaves. Consulte os [contratos HTTP](api.md#departamentos) e o [modelo de dados](database.md#modelo-de-aplicação).

## Mapas mentais

A Application valida as precondições das operações colaborativas, projeta referências autorizadas para cada destinatário e persiste o rascunho com seu recibo. O Hub cuida do transporte e da sala temporária. Veja [Colaboração](mind-maps.md#colaboração-em-tempo-real).


O módulo usa operações MediatR, escopo por departamento e uma revisão compartilhada por mapa. A publicação e as transições concorrentes estão em [Mapas mentais](mind-maps.md).

## Procedimentos e rascunhos

| Operação | Comportamento |
| --- | --- |
| Criar procedimento | Associa o usuário autenticado como autor e exige pelo menos um departamento selecionável. O request indica `Rascunho` ou `Publicado` e pode definir o nível mínimo de visibilidade. |
| Salvar rascunho de procedimento nunca publicado | Atualiza o próprio `Procedimento`, mantendo o status `Rascunho`. |
| Salvar revisão de publicado | Cria ou atualiza o `ProcedimentoRascunho` associado. A leitura continua mostrando a versão publicada e a edição passa a carregar a revisão. |
| Publicar | Na primeira publicação, Admin pode publicar diretamente. Ao revisar um procedimento publicado, todos os cargos seguem a rodada de aprovação e a publicação exige cobertura vigente de todos os departamentos. |
| Excluir rascunho | Descarta a revisão acessível ou remove o procedimento se ele ainda estiver em `Rascunho`. O identificador enviado é o do procedimento. |
| Excluir procedimento | Remove o procedimento e a revisão associada, quando presente. |

A lista de rascunhos combina procedimentos nunca publicados e revisões pendentes. A versão publicada permanece acessível durante a revisão. O envio cria uma rodada vinculada à versão salva. O Editor envia para aprovação. Em uma revisão, o Gestor que salvou as últimas alterações pode escolher aprovar seus departamentos ou encaminhar exclusivamente para Admin. Quando o Gestor não representa departamentos da revisão, o encaminhamento é para Admin. Na primeira publicação, conserva-se a aprovação automática dos departamentos do Gestor que salva e envia o próprio trabalho.

O Gestor ativo e autorizado decide pelos departamentos pendentes que representa. O Gestor de um departamento adicionado pode consultar uma revisão enviada e decidir pelo seu departamento nas rodadas abertas a gestores. Admin pode decidir pelos departamentos pendentes, inclusive sem vínculos, e aprovar a própria revisão. Reprovação exige parecer. Reenvio ou alteração de texto, título, descrição ou departamentos exige uma nova rodada. O procedimento conserva o autor original e o último editor. As decisões e os snapshots registram aprovações e o histórico registra quem publicou.

A publicação revalida as permissões e os vínculos departamentais vigentes do editor e dos gestores. A alteração de conta, role ou concessões usadas na decisão pode invalidar uma aprovação. O salvamento usa a versão informada pelo cliente. A transação serializa salvamento, envio, decisão e publicação por procedimento. O envio e as decisões geram eventos internos na outbox. A publicação gera uma notificação do aviso automático, que também exige acesso ao procedimento. [Contratos de aprovação](api.md#aprovação-de-procedimentos) · [Escopo e hierarquia](authentication.md#acesso-a-conteúdos)

## Exportação de procedimentos para PDF

`ExportarProcedimentoPdfHandler` reaproveita `GetProcedimentoByIdRequest` para aplicar o escopo de departamento, a autorização de rascunhos iniciais e a seleção do conteúdo da página de leitura. A revisão de um procedimento publicado continua exclusiva do fluxo de edição.

A Application depende de `IProcedurePdfService`. A Infrastructure normaliza JSON Tiptap e Markdown legado em marcação restrita, usando Markdig para o Markdown sem HTML bruto e AngleSharp como parser sem carregamento de recursos. O layout mapeia os elementos permitidos para texto, parágrafos, listas, tabelas e imagens nativos do QuestPDF. O PDF A4 é montado em memória com texto selecionável, cabeçalho, logo oficial e rodapé paginado.

A exportação resolve referências internas após verificar que o usuário pode acessar a imagem no contexto do procedimento. O armazenamento local também atende URLs legadas de imagens utilizadas em versões acessíveis. JPEG, PNG, WebP e GIF são aceitos com o limite de 5 MiB por imagem e 25 MiB de bytes únicos por documento. Uma imagem indisponível, externa ou fora dos limites recebe uma indicação textual. Links `http`, `https` e `mailto` permanecem clicáveis.

O modelo usa Lato e preserva as cores e dimensões principais do layout de impressão. As quebras de linha e página podem variar pela métrica tipográfica, pela largura disponível e pela paginação de tabelas. As colunas das tabelas têm larguras relativas iguais e o cabeçalho se repete quando forma um grupo independente. O layout conserva as proporções das imagens e pode redimensioná-las. As tarefas usam caixas gráficas com os estados marcado e desmarcado.

Cada processo aceita até duas exportações simultâneas. Há um prazo de 30 segundos para as etapas cooperativas de preparação, com conferência do prazo após a geração nativa síncrona. Capacidade ocupada, falha de renderização, prazo excedido ou licença indisponível resultam em HTTP 503. Veja o [guia de publicação](deployment.md#licença-em-produção) para a configuração da licença.

## Imagens e arquivos

| Item | Armazenamento e acesso |
| --- | --- |
| Imagem do editor | `ImageStorageService` grava em `Storage:ImagesPath` com nome gerado e extensão definida pelo MIME. O controller aceita JPEG, PNG, WebP e GIF até 5 MiB. A leitura por nome é autenticada. A API retorna uma URL construída com o esquema e host da requisição. |
| Arquivo de departamento | `ArquivoStorageService` guarda os bytes em `Storage:FilesPath/<id>/<nome>`. O MySQL guarda nome, tipo derivado da extensão, tamanho, data, autoria, visibilidade e departamentos. O upload aceita extensões permitidas e até 50 MiB por arquivo, com limite de requisição de 60 MiB. |

O caso de uso de upload de arquivo grava em disco e depois salva os metadados. Em caso de falha tenta limpar o arquivo gerado. A exclusão remove primeiro o registro de acesso e depois os bytes. A listagem e o download verificam departamento, visibilidade e permissão efetiva. Consulte a [referência de endpoints de arquivos](api.md#imagens-e-arquivos).

Para executar a API localmente, use [Desenvolvimento](development.md). Para gerar artefatos, use [Publicação](deployment.md).

## Exportação de mapas mentais

`ExportarMapaMentalHandler` solicita um snapshot autorizado pelo mesmo fluxo de consulta dos mapas. Para rascunhos, exige permissão de edição e a versão do agregado. A Infrastructure gera um SVG em memória, usando o catálogo de formas compartilhado com o frontend. O QuestPDF recebe esse SVG produzido internamente e reutiliza cabeçalho, rodapé e configuração de licença dos PDFs de procedimentos. O serviço de mapas aceita até duas gerações simultâneas por processo e aplica prazo cooperativo de 30 segundos. Consulte as [opções e limites](mind-maps.md#exportação-png-e-pdf).

## E-mail e recuperação de senha

A Application define os handlers MediatR de recuperação e a abstração `IEmailService`. A Infrastructure implementa a fila em memória, os templates HTML/texto e o transporte SMTP assíncrono. A dependência MailKit 5.1.0 usa MimeKit.Core 5.1.0, ambas MIT e com target `net10.0`. A mensagem incorpora a imagem institucional como recurso MIME. O serviço usa TLS em `SslOnConnect`, validação padrão de certificado e timeout de 15 segundos por padrão.

SMTP ausente ou indisponível não impede a inicialização da API. A rotina de e-mail registra a classe da falha, mantendo endereços, credenciais, tokens e respostas do servidor SMTP fora dos logs. O worker processa um item por vez e a fila não oferece entrega garantida. Há uma tentativa de envio por item. Uma indisponibilidade do SMTP ou reinicialização pode exigir uma nova solicitação pela interface. A redefinição concluída no banco permanece válida se o aviso de segurança não puder ser entregue. [Configuração local](development.md#smtp-para-recuperação-de-senha)

## Comunicação persistente

O produtor chama `ICommunicationOutbox.Enqueue` no mesmo escopo de DI da operação de negócio antes de persistir com a unidade de trabalho. A chamada adiciona o evento ao contexto e devolve seu identificador. A confirmação da transação libera o evento para o worker. Uma reversão descarta o evento junto com a operação.

No primeiro envio de uma GMUD normal, `EnviarGmudHandler` registra um evento apenas no canal de e-mail para cada validador. A numeração, a transição e os eventos são gravados na mesma transação. O bloqueio da GMUD e o código atribuído distinguem o primeiro envio da concorrência e dos reenvios. A política `gmud-initial-validation` consulta a permissão de visualizar a GMUD e exige que o primeiro ciclo ainda esteja em validação e que o destinatário continue designado e pendente. A expansão e a entrega já exigem uma conta ativa. A política fornece a rota de e-mail, que o worker combina com `PasswordRecovery__FrontendUrl`. A falta dessa origem entra no fluxo normal de log e retentativa.

A expansão cria uma entrega por evento, usuário e canal. Selecione o público por usuário, departamento, ID da role ou nível da role. Combine os seletores conforme o caso. Se houver vários seletores, a conta precisa corresponder a todos. Role e nível, quando combinados, devem corresponder à mesma role. O nível vem da claim persistida `rapidwiki:role-level` (valores `leitor`, `editor`, `gestor` e `admin`). Na ausência da claim, `User`, `Editor` e `Admin` equivalem respectivamente a `leitor`, `editor` e `admin`. A conta precisa estar ativa no Identity. A cada tentativa o worker consulta novamente o público e usa o endereço corrente da conta. No canal interno, a role nativa Admin entra no público de todos os eventos internos. A chave composta mantém uma entrega mesmo quando Admin também satisfaz os seletores.

Registre uma implementação de `ICommunicationResourceAccess` para cada tipo de recurso publicado. A política recebe o usuário e o recurso e deve consultar as regras e os dados atuais de acesso. Um recurso sem política é recusado. Para permitir a abertura pela central, implemente também `GetNotificationPath` com a rota interna da SPA construída a partir de segmentos confiáveis e do ID do recurso. `ICommunicationReader.ReadAsync` usa o usuário autenticado e devolve apenas conteúdo de uma entrega interna concluída cujo público e acesso ainda sejam válidos. O conteúdo de e-mail é texto com versão HTML escapada.

O canal SMTP reaproveita o serviço e a configuração TLS de recuperação de senha. Use as configurações de ambiente e segredos da API para credenciais. A falha de envio não afeta a transação de negócio. O worker registra o tipo da falha, o evento, o canal e a tentativa. Ele repete a entrega com espera exponencial e encerra após oito tentativas. A entrega SMTP tem semântica de pelo menos uma vez, não de exatamente uma vez: a deduplicação evita múltiplas linhas para o mesmo evento, usuário e canal, mas não torna o envio externo idempotente. Se o servidor aceitar a mensagem e o processo falhar, a conexão cair ou a confirmação MySQL falhar antes de persistir o status `Delivered`, a linha permanece pendente e uma retentativa pode enviar outra cópia.

A central consulta o canal interno concluído e revalida o público e a política do recurso antes de listar, contar, marcar como lido ou devolver a rota. O worker tenta sinalizar a conexão após confirmar a entrega no MySQL. A falha de SignalR mantém o registro concluído. A SPA recupera entregas perdidas durante desconexões consultando a API. A central exibe os eventos registrados pelos respectivos produtores da outbox.

O contador filtra entregas não lidas pelo índice e agrupa o total por tipo e ID de recurso. Cada consulta valida a política uma vez por recurso. O histórico varre lotes ordenados pela data e pelo ID até completar a página e encontrar a próxima entrega visível. A busca de assunto e prévia usa apenas os IDs autorizados daquela página.

Os testes da comunicação reutilizam o MySQL local descartável configurado por `RAPIDWIKI_GMUD_TEST_MYSQL`, com schemas exclusivos e SMTP simulado.

Para conferir a entrega das GMUDs com o transporte real, execute `GmudEmailTests` com MySQL descartável e `RAPIDWIKI_GMUD_TEST_SMTP_PORT` apontando para a porta de um coletor SMTP em `127.0.0.1`. Configure o coletor para armazenar as mensagens localmente, com TLS implícito e autenticação de teste (`rapidwiki@example.test`, senha fictícia `smtp-teste`). Use um certificado cujo SAN inclua o IP `127.0.0.1` e cuja cadeia seja confiável no ambiente do processo de testes. Disponibilize a lista de revogação (CRL) no endereço indicado pelo certificado quando o cliente a consultar. Os cenários de matriz, departamentos e lembretes usam o mesmo transporte da aplicação nesse modo. Os cenários de falha controlada continuam usando a simulação.

Uma `SslHandshakeException` depois de o worker materializar uma entrega de e-mail indica falha na negociação TLS. Confira o SAN, a cadeia de confiança e a disponibilidade da CRL do coletor antes de repetir a validação. A tentativa segue o agendamento da outbox e a central pode registrar a entrega do seu próprio canal enquanto o e-mail permanece pendente.

## Mural de avisos

Cada primeira publicação ou revisão publicada de procedimento ou mapa mental e cada upload de arquivo departamental cria um aviso automático com ciência obrigatória e um evento interno `AvisoAutomatico`. A unidade de trabalho grava o recurso, o aviso, a coorte e a outbox em conjunto. Versões do recurso e controles de concorrência serializam publicações da mesma revisão. Para procedimentos, o aviso distingue primeira publicação de atualização, registra título e departamentos e exibe responsável, data, horário e acesso ao procedimento. A consulta, os indicadores e a ciência voltam a verificar o acesso ao procedimento. A edição de rascunhos e o upload de imagens do editor ficam fora desse fluxo. As solicitações e decisões de aprovação continuam na central individual. O evento de publicação de procedimento anterior permanece legível no histórico da central.

A coorte inclui contas ativas com acesso departamental, nível e permissões de leitura e mural, além da role nativa Admin. A central revalida o acesso ao aviso e ao recurso antes da entrega e ao consultar a notificação. O mural guarda o aviso genérico para ciência e revalida o recurso antes de fornecer seu link. A categoria reservada é criada pela migration `20261219190000_AddCategoriaAvisoAutomatico`. Cada revisão publicada gera sua própria ciência.

O worker consulta até 50 agendamentos vencidos a cada 30 segundos. A publicação manual e a agendada bloqueiam a mesma linha do aviso e gravam destinatários, instante de publicação e evento `AvisoManual` na mesma transação. Em caso de categoria inativa ou público vazio, o agendamento retorna a rascunho e mostra o motivo na gestão. Falhas transitórias mantêm o agendamento disponível para nova tentativa. A exclusão e a edição usam o mesmo bloqueio de linha da publicação. Quando a publicação já ocorreu, a API recusa a exclusão. Uma edição relevante grava um novo snapshot do título, conteúdo e prioridade na mesma transação. A coorte, a categoria, o instante da publicação original e a exigência de ciência permanecem os mesmos. A transação da revisão também grava na outbox um evento interno `AvisoManualRevisao` para os destinatários da coorte persistida. Só a criação da versão grava esse evento. A prévia é genérica e o acesso ao aviso é revalidado na entrega e na central.

O público é recalculado pelas contas ativas e seus vínculos atuais. A regra combina departamentos por OR, cargos por OR e os dois grupos por AND quando ambos têm seleções. Em seguida, une inclusões ativas, aplica exclusões e remove duplicidades. Sem filtros, um aviso direcionado depende das inclusões individuais. Um aviso geral abrange as contas ativas na publicação. A central notifica os destinatários definitivos e os administradores por meio da outbox, com uma prévia genérica e link para o mural. O detalhe verifica separadamente o acesso ao procedimento ou à GMUD vinculada. [Persistência](database.md#categorias-de-avisos)

A publicação cria a versão 1. O sistema solicita ciência quando o autor marca a opção em um aviso manual e sempre solicita ciência em avisos com origem automática. A geração de avisos automáticos é implementada pela #61. A confirmação exige ação explícita do destinatário na versão corrente. Repetir uma confirmação já registrada conserva seu primeiro horário. A central de notificações tem seu próprio registro de leitura.

O acompanhamento usa a coorte publicada como denominador, inclusive para versões anteriores. Visualização e confirmação são contadas por pessoa e versão. A confirmação também registra uma visualização quando ela ainda está ausente. Para avisos sem exigência de ciência, a quantidade de pendências é zero e o percentual de confirmação é nulo.

O IP vem de `HttpContext.Connection.RemoteIpAddress`, após o middleware de forwarded headers quando `PasswordRecovery__TrustLoopbackProxy` habilita a confiança no proxy local. O controller não lê cabeçalhos de IP enviados pelo cliente. O worker limpa IP e User-Agent após 90 dias, com verificação diária. Os horários das interações e os snapshots de versão ficam associados ao aviso publicado. [Persistência](database.md#ciência-e-versões-de-avisos)

## Atividades de conteúdo

Os handlers de procedimentos e mapas mentais adicionam atividades ao mesmo
`DbContext` que grava a operação. A gravação única também inclui, quando
aplicável, as decisões. Cada publicação grava o snapshot imutável do conteúdo,
a atividade de publicação, o aviso automático com ciência obrigatória e o
evento interno da outbox na mesma transação. Um salvamento sem
alteração relevante ou uma tentativa rejeitada não acrescenta eventos.

No mapa mental, a linha do tempo registra o salvamento integral quando há
mudança e registra operações colaborativas quando mudam título, descrição ou
departamentos. As operações individuais de nós e conexões ficam no fluxo de
colaboração, e a publicação registra o resultado da revisão.
[Contrato da API](api.md#atividades-de-conteúdo) · [Persistência](database.md#atividades-de-procedimentos-e-mapas-mentais)
