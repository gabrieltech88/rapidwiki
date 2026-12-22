# Banco de dados

A RapidWiki usa MySQL com EF Core 9.0.19 e o provedor Pomelo 9.0.0. `AddInfrastructure` lê `ConnectionStrings:DefaultConnection` e detecta a versão do servidor com `ServerVersion.AutoDetect`. O [RapidWikiDbContext](../RapidWiki.Backend/RapidWiki.Infrastructure/Persistence/RapidWikiDbContext.cs) estende `IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>`.

## Mapas mentais

`AddOperacoesColaborativas` acrescenta recibos duráveis com chave composta de mapa, revisão e operação. A alteração do rascunho e a gravação do recibo usam a mesma transação. Cursores, reservas e prévias são efêmeros.


A migration `AddMapasMentais` acrescenta mapa, revisão e dois conjuntos de vínculos com departamentos. Veja [modelo e controle de versão](mind-maps.md#domínio-e-persistência).

## Modelo de aplicação

| Entidade | Dados e restrições |
| --- | --- |
| `Usuario` | GUID compartilhado com a conta Identity pelo código, nome, indicador `DeveAlterarSenha` e marca `Gerente` (aprova GMUD emergencial). O modelo EF não declara uma FK entre `Usuarios` e `AspNetUsers`. |
| `Departamento` | GUID e nome com índice único. A associação com usuários delimita o acesso em consultas da aplicação. |
| `DepartamentoFavorito` | Preferência por conta na tabela `DepartamentosFavoritos`. Chave primária `(UsuarioId, DepartamentoId)`, data de criação em UTC e exclusão em cascata ao excluir o usuário ou o departamento. |
| `Procedimento` | Título, descrição, conteúdo, status, datas de criação/alteração e departamentos. Autor obrigatório, com exclusão do autor restrita enquanto houver referência. O último atualizador é opcional. |
| `ProcedimentoRascunho` | Conteúdo e metadados da revisão, editor obrigatório e vínculo com um procedimento. `ProcedimentoId` é único, permitindo até uma revisão por procedimento. |
| `Arquivo` | Nome, tipo, tamanho em bytes, data e departamentos. O GUID identifica o diretório usado para o conteúdo em disco. |
| `Gmud` e filhas | Requisição de mudança e suas listas: executores, validadores, passos, comunicações, histórico e ocorrências. Veja [GMUD](#gmud). |

O modelo usa GUIDs nas entidades. O status de procedimento é enum no domínio e inteiro no banco. Os casos de uso exigem ao menos um departamento para gravar procedimentos e arquivos. A cardinalidade do schema nas tabelas associativas admite zero vínculos.

## Relacionamentos

O diagrama representa as relações persistidas no [snapshot de migrations](../RapidWiki.Backend/RapidWiki.Infrastructure/Persistence/Migrations/RapidWikiDbContextModelSnapshot.cs). As tabelas `AspNet*` são gerenciadas pelo Identity no mesmo banco.

```mermaid
erDiagram
    Usuarios ||--o{ Procedimentos : "autoria"
    Usuarios |o--o{ Procedimentos : "ultima atualizacao"
    Usuarios ||--o{ ProcedimentosRascunhos : "edicao"
    Procedimentos ||--o| ProcedimentosRascunhos : "revisao"
    Usuarios ||--o{ UsuarioDepartamentos : "vinculo"
    Departamentos ||--o{ UsuarioDepartamentos : "vinculo"
    Usuarios ||--o{ DepartamentosFavoritos : "preferencia"
    Departamentos ||--o{ DepartamentosFavoritos : "departamento favorito"
    Departamentos ||--o{ ProcedimentoDepartamentos : "vinculo"
    Procedimentos ||--o{ ProcedimentoDepartamentos : "vinculo"
    Departamentos ||--o{ ArquivosDepartamentos : "vinculo"
    Arquivos ||--o{ ArquivosDepartamentos : "vinculo"
    ProcedimentosRascunhos |o--o{ Departamentos : "departamentos da revisao"
    AspNetUsers ||--o| AspNetUserRoles : "possui"
    AspNetRoles ||--o{ AspNetUserRoles : "atribui"
    AspNetUsers ||--o{ AspNetUserClaims : "possui"
    AspNetUsers ||--o{ AspNetUserLogins : "possui"
    AspNetUsers ||--o{ AspNetUserTokens : "possui"
    AspNetRoles ||--o{ AspNetRoleClaims : "possui"
```

As associações de usuários, procedimentos publicados ou em rascunho inicial, e arquivos a departamentos usam tabelas intermediárias com chaves compostas. Já a coleção `ProcedimentoRascunho.Departamentos` usa uma relação por convenção no snapshot. A FK de sombra `ProcedimentoRascunhoId` é opcional em `Departamentos`. Essa relação difere do vínculo muitos-para-muitos de `Procedimento`.

## GMUD

As tabelas da GMUD foram criadas pela migration `AddGmud`, que também acrescenta a coluna `Gerente` (booleano, padrão `false`) em `Usuarios`. A migration `GmudConcorrenciaENumeracao` adiciona a versão de concorrência em `Gmuds` e a tabela `GmudSequencias`, com a última sequência reservada por ano. A carga inicial usa o maior sufixo numérico já registrado em cada ano. A migration `GmudDocumentacoesEComunicacaoUsuario` adiciona a coluna `Gmuds.Documentacoes` (lista JSON de links, inicializada com `[]` nas GMUDs existentes) e a coluna opcional `GmudComunicacoes.UsuarioId`, com FK para `Usuarios`. `GmudParticipantes` cria os vínculos de gestores envolvidos e adiciona a FK opcional de responsável cadastrado em `GmudPassos`; as linhas antigas mantêm `ResponsavelUsuarioId = null`. O telefone do usuário usa a coluna `PhoneNumber` que o Identity já tem em `AspNetUsers`, sem migration. O processo e as regras estão em [GMUD](gmud.md).

| Tabela | Dados e restrições |
| --- | --- |
| `Gmuds` | Código `GMUD-AAAA-NNNN` único e nulo até o envio, GMUD de origem (correção), título (até 120), tipo, prioridade, status, risco e resultado como inteiros, textos da descrição, dos riscos da execução e da não implementação e da observação sobre clientes, protocolos IXC e ambientes afetados como listas de texto em JSON (`longtext`), janela com data alternativa, backup de dados, indicadores de indisponibilidade e de clientes, aprovação do gerente (emergencial), encerramento e data de conclusão. Índices em `Status` e `InicioPrevisto`. |
| `GmudExecutores` | Usuário executor. Índice único em `(GmudId, UsuarioId)` |
| `GmudValidadores` | Usuário validador. Validação do plano: posição (De acordo ou Não de acordo), observação e data. Validação da execução: avaliação (Sem ressalvas ou Com ressalvas), comentário e data. Índice único em `(GmudId, UsuarioId)` |
| `GmudGestoresEnvolvidos` | Vínculo entre GMUD e usuário de nível Gestor, com índice único `(GmudId, UsuarioId)`; acompanhamento não altera permissões operacionais |
| `GmudPassos` | Ordem, descrição, responsável em texto (até 200), vínculo opcional ao usuário explicitamente selecionado (`ResponsavelUsuarioId`), status, horário e usuário que registrou a execução |
| `GmudComunicacoes` | Ordem, parte e contato (até 200), canal, momento, indicador de envio, horário e usuário que registrou |
| `GmudHistorico` | Usuário, papel do usuário na ação, ação, status anterior e novo, comentário e data. Índice em `(GmudId, Data)` |
| `GmudOcorrencias` | Tipo, descrição, setor afetado opcional, quem registrou e quando |
| `GmudSequencias` | Ano como chave primária e último número atribuído. A reserva é confirmada com a transição da GMUD. |

As tabelas filhas são excluídas em cascata com a GMUD. As referências a `Usuarios` (solicitante, responsável técnico, aprovador, executor, validador, gestor envolvido, responsável cadastrado de passo, quem registrou passos, comunicações e ocorrências e autor do histórico), a `Departamentos` e à GMUD de origem usam `Restrict`: um departamento citado em ocorrência de GMUD não pode ser excluído, e o caso de uso responde `409` antes de chegar ao banco. Os IDs são gerados pelo domínio (`ValueGeneratedNever`), o que permite ao EF inserir as linhas filhas novas de uma GMUD já carregada. As colunas de data guardam UTC.

```mermaid
erDiagram
    Usuarios ||--o{ Gmuds : "solicitante"
    Usuarios |o--o{ Gmuds : "responsavel tecnico"
    Usuarios |o--o{ Gmuds : "aprovador"
    Gmuds ||--o{ GmudExecutores : "executores"
    Usuarios ||--o{ GmudExecutores : "executor"
    Gmuds ||--o{ GmudValidadores : "validadores"
    Usuarios ||--o{ GmudValidadores : "validador"
    Gmuds ||--o{ GmudGestoresEnvolvidos : "acompanhamento"
    Usuarios ||--o{ GmudGestoresEnvolvidos : "gestor envolvido"
    Gmuds ||--o{ GmudPassos : "plano"
    Usuarios |o--o{ GmudPassos : "responsável cadastrado"
    Gmuds ||--o{ GmudComunicacoes : "comunicacao"
    Gmuds ||--o{ GmudHistorico : "historico"
    Usuarios ||--o{ GmudHistorico : "autor"
    GmudTiposCatalogo ||--o{ Gmuds : "tipo estável"
    Gmuds ||--o{ GmudDepartamentosImpactados : "impacto"
    Departamentos ||--o{ GmudDepartamentosImpactados : "departamento impactado"
    Gmuds ||--o{ GmudOcorrencias : "ocorrencias"
    Departamentos |o--o{ GmudOcorrencias : "setor afetado"
    Gmuds |o--o{ Gmuds : "correcao"
```

## Migrations e seed

Os arquivos e o snapshot ficam em [Infrastructure/Persistence/Migrations](../RapidWiki.Backend/RapidWiki.Infrastructure/Persistence/Migrations/). A API usa `Database.MigrateAsync()` antes de atender e em seguida chama `DatabaseSeeder`, que prepara roles e o administrador inicial conforme a configuração.

Para mapas mentais, aplique `20261210134108_AddMapasMentais` e depois `20261210150734_AddOperacoesColaborativas`. A primeira cria a persistência de mapas, rascunhos e vínculos departamentais. A segunda cria o registro de operações confirmadas e sustenta a idempotência. O conteúdo v1 e v2 é armazenado em JSON.

A migration `AddDepartamentosFavoritos` cria a tabela de preferências. Os dados de acesso continuam definidos pelos vínculos e perfis existentes.

A migration `AddGmud` cria as tabelas da GMUD e a coluna `Usuarios.Gerente`. Ela ainda não foi publicada e foi regenerada ao longo do desenvolvimento; um banco local que aplicou uma versão anterior dela, ou as migrations `GmudValidadoresExecutores` e `GmudRecursosNecessarios`, precisa revertê-las com o código daquela versão (`dotnet ef database update AddDepartamentosFavoritos`) antes de aplicar a atual. A reversão apaga as GMUDs locais.

Para gerar uma migration, use a ferramenta `dotnet-ef` na mesma versão do EF Core (9.0.19) e o projeto da API como inicialização, com `ASPNETCORE_ENVIRONMENT=Development` para ler a conexão local. A detecção da versão do MySQL exige o banco acessível.

```sh
dotnet tool install --global dotnet-ef --version 9.0.19
dotnet ef migrations add NomeDaMigration --project ./RapidWiki.Backend/RapidWiki.Infrastructure --startup-project ./RapidWiki.Backend/RapidWiki.Api --output-dir Persistence/Migrations
```

Ao mudar o modelo com autorização, revise juntos entidade, mapeamento, migration gerada, snapshot e impacto em registros existentes. Confira o banco selecionado e valide em um MySQL local dedicado. A aplicação não oferece um procedimento operacional versionado para rollback de schema em produção. Consulte [Ambiente local](development.md) e [Publicação](deployment.md).

## Auditoria administrativa

A migration `AddAuditoriaAdministrativa` cria a tabela `AuditoriaAdministrativa` com estados em JSON. O estado anterior é nulo na criação e o posterior é nulo na exclusão. Ator e recurso são armazenados por ID, sem chaves estrangeiras, para manter o histórico mesmo quando cadastros são removidos. Há índices para consultar por recurso e data ou pelo identificador que agrupa a operação.

As colunas de versão em departamentos, categorias de avisos e opções da GMUD impedem a gravação de estados anteriores desatualizados em edições concorrentes. Os registros existentes passam a ter versão na primeira gravação. A auditoria começa com as operações feitas após a migration, sem preencher histórico retroativo.

O contexto aceita inserções na trilha e rejeita alterações e exclusões. A API não expõe a tabela. Restrinja consultas diretas às contas de banco autorizadas a acessar a trilha. A reversão da migration remove a tabela e seu histórico.

## Outbox de comunicação

`CommunicationOutbox` guarda eventos confirmados com a referência ao recurso e os seletores de público. `CommunicationDeliveries` guarda o estado e a próxima tentativa por chave primária composta de evento, usuário e canal. A expansão e seus registros são confirmados juntos. Os workers usam MySQL 8 com `FOR UPDATE SKIP LOCKED` para distribuir o trabalho entre instâncias. Cada entrega mantém o lock da própria linha até registrar seu resultado. Se a transação for revertida, outro worker poderá reprocessar a entrega.

A migration `AddGmudNotificationMatrix` introduz `CommunicationTargets`, com chave de evento e conta, e campos de disponibilidade, expiração e cancelamento na outbox. Os seletores e os eventos legados continuam válidos. A reversão da migration remove os eventos com público explícito e suas entregas porque a versão anterior do schema não representa esse público. Faça a atualização ou reversão com os workers da versão anterior parados.


## Roles hierárquicas

A migration `HierarchicalRoles` preenche as claims de nível e permissões das roles existentes e cria o índice único de `AspNetUserRoles.UserId`. Para vínculos legados múltiplos, preserva Admin antes de Editor e usa o ID da role para desempatar vínculos de igual prioridade. Contas sem vínculo recebem `User` quando a role legada está presente. Uma role personalizada preexistente com o nome `Gestor` mantém seu ID e vínculos sob um nome legado, para liberar o nome da nova role nativa. A reversão do índice não restaura os vínculos múltiplos anteriores.

## Categorias de avisos

A migration `AddCategoriasAvisos` cria `CategoriasAvisos` com UUID, nome único e estado ativo. Ela insere Comunicado geral, Documentação e Manutenção uma vez, com UUIDs fixos, e concede a permissão de gestão à role Admin preexistente. O histórico de migrations controla a execução do seed. Reiniciar a API preserva renomeações, desativações e exclusões intencionais.

A migration `AddMuralAvisos` habilita as permissões do mural nos cargos existentes conforme seu nível e cria `Avisos` com FK de categoria e `ON DELETE RESTRICT`. A atribuição de uma categoria nova, o agendamento e a publicação validam a categoria ativa sob lock de linha na transação de escrita. A publicação registra o nome da categoria exibido no histórico.

`AvisoDestinatarios` guarda o público definitivo, com chave composta por aviso e usuário. A exclusão do aviso remove essas linhas em cascata. Os identificadores de autor e destinatário ficam registrados mesmo após a remoção de uma conta. A reversão da migration elimina os avisos, seus destinatários e os registros de outbox do tipo `AvisoManual`.

## Central de notificações

`20261217004209_AddNotificationCenter` adiciona `ReadAt` anulável e um índice por usuário, canal, status e data de leitura em `CommunicationDeliveries`. As entregas internas já concluídas começam como não lidas. A data registra a primeira leitura, independentemente de eventual ciência registrada pelo módulo produtor.

A tabela `NotificationSessionRevocations` guarda identificadores dos tickets encerrados e o limite de validade da revogação. O logout elimina entradas expiradas. A tabela serve à revalidação das rotas da central e das conexões de seu hub.

## Catálogos da GMUD

A migration `AddGmudFinalAdjustments` cria os vínculos em `GmudDepartamentosImpactados` e semeia `GmudTiposCatalogo` com os IDs existentes de Normal e Emergencial. As GMUDs legadas começam com o conjunto de departamentos vazio. Os tipos, estados, ocorrências e histórico existentes são preservados, e a migration não gera outbox. A nova permissão administrativa é concedida ao cargo nativo Admin. A reversão remove os vínculos gerais de impacto e os metadados editáveis dos tipos.

A migration `AddGmudCatalog` semeia os ambientes existentes e quatro opções de impacto correspondentes às combinações de indisponibilidade e impacto aos clientes. As referências são preenchidas a partir dos nomes e flags gravados. Nomes de ambientes fora da lista original ficam catalogados como inativos. O JSON de ambientes e os campos estruturados das GMUDs existentes são preservados. As FKs restringem a exclusão de opções referenciadas, inclusive por GMUDs antigas. Cada referência conserva o nome selecionado para exibição histórica.


## Visibilidade de conteúdos

A migration `AddContentAccess` persiste o nível do autor, o nível mínimo de visibilidade, o nível que o definiu e o identificador do responsável pela restrição em procedimentos, mapas mentais e arquivos. Ela mantém a visibilidade departamental de registros legados com nível mínimo Leitor. Nos procedimentos e mapas existentes, o nível de autoria inicial vem da role disponível na migração, com Editor como fallback. Arquivos legados não registravam remetente e recebem nível de autoria Editor. Arquivos novos registram o remetente e seu nível.

A tabela `ImagemProcedimento` guarda a relação entre o nome gerado, o remetente e, após o primeiro salvamento, o procedimento associado. A leitura de imagens legadas usa referências nas versões já salvas, condicionadas ao acesso atual ao procedimento. Imagens legadas sem referência ficam indisponíveis na API. [Regras de conteúdo](authentication.md#acesso-a-conteúdos)


## Aprovação de procedimentos

A migration `AddProcedureApproval` cria `ProcedimentoAprovacao` e `ProcedimentoAprovacaoDepartamento`. A primeira tabela guarda a rodada, o solicitante, o parecer de reprovação e o vínculo com a versão do procedimento. A segunda guarda as decisões positivas por departamento, com a conta, a role, a assinatura de autorização vigente e o indicador de aprovação automática. O índice por procedimento e versão impede duas rodadas concorrentes para a mesma versão.

Edições incrementam a versão do procedimento. Uma rodada anterior fica no histórico e deixa de valer para publicação. O procedimento existente mantém o estado de publicação e o conteúdo. A migration acrescenta `procedimentos.aprovar` às roles nativas Gestor e Admin. Para gestores com roles personalizadas existentes, a concessão é feita em Identidade e acesso.


## Ciência e versões de avisos

`AddCienciaAvisos` cria `AvisoVersoes` e `AvisoCiencias`. A primeira tabela guarda snapshots por aviso e número de versão. A segunda usa a chave composta de aviso, versão e usuário e referencia tanto o snapshot quanto o destinatário em `AvisoDestinatarios`. A migration registra a versão 1 dos avisos que já estavam publicados, com o conteúdo e a data existentes, e mantém a coorte gravada pela #55. Esses avisos anteriores começam sem exigência de ciência e sem visualizações ou confirmações registradas. A aplicação da migration pressupõe a parada dos workers da versão anterior, que ainda publicam sem gravar o snapshot.

Visualização e confirmação armazenam separadamente o primeiro instante em UTC, o IP e o User-Agent de cada ação. IP e User-Agent são apagados após 90 dias pelo worker. Os horários e o vínculo com a versão permanecem para preservar o histórico. A API de acompanhamento não retorna os metadados técnicos. A reversão da migration elimina o histórico de versões e de ciência e as notificações de revisão, preservando no aviso o conteúdo corrente.

### Histórico de procedimentos e mapas mentais

`AddVersoesPublicadas` cria os snapshots e seus vínculos de departamentos e
arquivos. O número é único por conteúdo. Procedimentos têm um contador de
publicações próprio e mapas reutilizam `VersaoPublicada`. A transação da
publicação grava também o snapshot e usa o controle de concorrência do
agregado. Os departamentos históricos preservam identificador e nome mesmo
quando o cadastro muda. A autorização consulta os vínculos atuais do usuário.

A primeira publicação de um procedimento após a migration recebe o número 1.
Mapas seguem sua numeração existente. A migration cria a estrutura vazia e as
publicações anteriores à mudança não entram no histórico.

Imagens históricas usam o armazenamento existente. Links internos de download
mantêm o arquivo protegido contra exclusão enquanto fizer parte de um snapshot
e o download continua sujeito às permissões do arquivo. A exclusão definitiva
do conteúdo remove seus snapshots e libera as referências aos anexos.

## Migração histórica para v1.3.0

A migration complementar preenche a V1 de procedimentos legados publicados
e registra a criação original dos procedimentos com o contexto disponível.
Veja [regras, consultas e rollback](migration-v1.3.0.md).

## Atividades de procedimentos e mapas mentais

A migration `20261219163114_AddAtividadesConteudo` cria `AtividadesConteudo`
e `AtividadesConteudoDepartamentos` após `AddVersoesPublicadas`. As tabelas
começam vazias. A migration de dados `20261219190000_AddCategoriaAvisoAutomatico`
insere a categoria reservada dos avisos e não altera o modelo do EF. As duas
migrations são independentes. Os índices por conteúdo e ID do evento atendem à paginação
por cursor e os vínculos departamentais guardam o escopo no momento da ação.

Os eventos são somente de inserção e guardam identificadores, nome do ator,
data UTC, versão, publicação e metadados mínimos. Excluir o conteúdo ou uma
conta preserva os registros. A API exige um conteúdo acessível para consultá-los.
O `DbContext` rejeita alterações e exclusões de eventos e de seus vínculos.
A reversão da migration remove as duas tabelas de atividades.
