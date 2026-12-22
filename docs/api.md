# API HTTP

A API usa o prefixo `/app/v1`. Envie JSON em camelCase para os corpos indicados e `multipart/form-data` para uploads. Os IDs são GUIDs representados como strings no JSON. Os valores de `status` de procedimentos são `Rascunho` e `Publicado`. Envie o cookie de sessão nas operações autenticadas. O [guia de autenticação](authentication.md) explica como obtê-lo.

Cada seção traz o prefixo completo do grupo. Os sufixos nas tabelas são relativos a esse prefixo. **Sessão** indica qualquer usuário autenticado, sujeito às regras de acesso do caso de uso.

## Sessão e identidade

Prefixo `/app/v1/auth`.

| Método e sufixo | Acesso | Entrada | Sucesso |
| --- | --- | --- | --- |
| `POST /sign_in` | Anônimo | `{email, password}` | `200`, `{id, role}` e cookie |
| `GET /me` | Sessão | — | `200`, `{id, nome, role, deveAlterarSenha}` |
| `PUT /change_password` | Sessão | `{senhaAtual, novaSenha}` | `204` |
| `POST /sign_out` | Sessão | — | `204`, encerra a sessão |
| `POST /create_role` | `Admin` | `{roleName}` | `201`, GUID da role como string |

## Usuários

Prefixo `/app/v1/auth`. Todas estas rotas exigem `Admin`.

| Método e sufixo | Entrada | Sucesso |
| --- | --- | --- |
| `GET /get_users` | Query `page` (padrão 1), `search` opcional por nome | `200`, página de usuários |
| `GET /password_policy` | — | `200`, `{requiredLength, requiredUniqueChars, requireNonAlphanumeric, requireLowercase, requireUppercase, requireDigit}` |
| `POST /create_user` | `{nome, email, telefone?, password, departamentoIds, role, gerente}` | `201`, `{id}` |
| `PUT /update_user` | `{id, nome, email, telefone?, departamentosIds, role, gerente?}` | `200`, GUID do usuário como string |
| `PUT /update_user_status` | `{id, ativo}` | `204` |

O item de usuário contém `id`, `nome`, `email`, `telefone`, `role`, `ativo`, `gerente` e `departamentos`, com `{id, nome}` em cada vínculo. `gerente` marca quem aprova GMUD emergencial. Na criação, o padrão é `false`. Na atualização, omitir o campo preserva o valor existente e enviar `true` ou `false` atribui ou remove a marca. `telefone` é texto livre e opcional (fixo, celular ou ramal), com até 30 caracteres; vazio é gravado como `null` em `AspNetUsers.PhoneNumber`. Na atualização, omitir `telefone` apaga o valor. Acima do limite, as duas rotas respondem `400` com o erro em `telefone`. A criação usa `departamentoIds` (array de GUIDs, vazio por padrão). A atualização usa `departamentosIds` (array de GUIDs com pelo menos um departamento).

A política de senha vem das opções efetivas do ASP.NET Core Identity, que valida a senha no cadastro. `POST /create_user` retorna `400` para dados inválidos, inclusive senha e departamento, e `409` para e-mail já cadastrado. Esses erros retornam `ValidationProblemDetails` com `type` igual a `urn:rapidwiki:create-user-validation` e mensagens em português em `errors`, indexadas por `nome`, `email`, `telefone`, `password`, `role` ou `departamentoIds`. Erros de leitura do JSON usam a resposta padrão de validação do ASP.NET Core. Falhas inesperadas retornam `500` com uma mensagem genérica.

## Categorias de avisos

As rotas de `/administracao/categorias-avisos` sob `/app/v1` exigem a permissão `administracao.gerenciar-categorias-avisos`, exclusiva da role nativa Admin. A representação de uma categoria tem os campos `id` (UUID), `nome` e `ativa` (booleano).

| Método e caminho relativo ao catálogo | Entrada | Resposta |
| --- | --- | --- |
| `GET /` | — | `200` com todas as categorias, inclusive inativas, ordenadas por nome |
| `GET /{id}` | — | `200` com a categoria |
| `POST /` | `{"nome":"Treinamento"}` | `201` com a categoria ativa e o cabeçalho `Location` |
| `PUT /{id}` | `{"nome":"Comunicados internos"}` | `200` com a categoria renomeada |
| `PUT /{id}/status` | `{"ativa":false}` ou `{"ativa":true}` | `200` com a categoria no estado solicitado |
| `DELETE /{id}` | — | `204` após excluir uma categoria sem referências |

O nome é obrigatório, tem até 100 caracteres e é armazenado sem espaços externos. Nomes iguais, inclusive variantes de maiúsculas ou acentos, geram `409`. Entrada inválida gera `400` e categoria inexistente gera `404`. A exclusão bloqueada por referência no banco retorna `409` e permite optar pela desativação.

## Departamentos

Prefixo `/app/v1/departamento`.

| Método e sufixo | Acesso | Entrada | Sucesso |
| --- | --- | --- | --- |
| `GET /get_all_departamentos` | Sessão | — | `200`, lista de `{id, nome}` no escopo do usuário |
| `GET /favoritos` | Sessão | — | `200`, lista de `{id, nome}` dos favoritos acessíveis |
| `PUT /{id}/favorito` | Sessão | GUID na rota | `204`, inclusive se já for favorito |
| `DELETE /{id}/favorito` | Sessão | GUID na rota | `204`, inclusive se o favorito já estiver ausente |
| `GET /get_departamentos_para_procedimento` | `Admin` ou `Editor` | — | `200`, lista de `{id, nome}` para seleção no formulário |
| `POST /create_departamento` | `Admin` | `{nome}` | `201`, `{id, nome}` |
| `PUT /update_departamento` | `Admin` | `{id, nome}` | `200`, GUID do departamento como string |
| `DELETE /delete_departamento/{id}` | `Admin` | GUID na rota | `204`; `409` se o departamento aparece em ocorrências de GMUD |

Os três endpoints de favoritos usam a conta da sessão. A inclusão retorna `404` quando o departamento não existe ou está fora do escopo de acesso. A listagem omite departamentos cujo acesso foi revogado. A remoção aceita o GUID do departamento mesmo após a revogação.

A exclusão de um departamento retorna `409` enquanto ele estiver vinculado a uma [versão publicada ou rascunho de mapa mental](mind-maps.md#domínio-e-persistência).

## Procedimentos e rascunhos

Prefixo `/app/v1/procedimento`. Os handlers e repositórios aplicam o escopo de leitura, edição e exclusão descrito em [Autenticação](authentication.md#perfis-e-escopo-de-acesso) e as transições em [Backend](backend.md#procedimentos-e-rascunhos).

| Método e sufixo | Acesso | Entrada | Sucesso |
| --- | --- | --- | --- |
| `GET /get_procedimentos` | Sessão | Query `page`, `search`, `departamentoId` e `status` | `200`, página de procedimentos |
| `GET /get_procedimento_by_id/{id}` | Sessão | GUID na rota | `200`, detalhe do procedimento |
| `GET /{id}/pdf` | Sessão e permissão de leitura | GUID na rota | `200`, PDF para download |
| `GET /get_procedimento_for_edit/{id}` | `Admin` ou `Editor` | GUID na rota | `200`, detalhe para edição, priorizando a revisão existente de publicado |
| `GET /get_rascunhos` | `Admin` ou `Editor` | Query `page` e `search` | `200`, página de rascunhos |
| `POST /create_procedimento` | `Admin` ou `Editor` | `{titulo, descricao, departamentosIds, conteudo, status}` | `201`, GUID do procedimento como string |
| `PUT /update_procedimento` | `Admin` ou `Editor` | Mesmos campos da criação mais `id` e `versao` | `200`, GUID do procedimento como string |
| `DELETE /delete_procedimento/{id}` | `Admin` ou `Editor` | GUID do procedimento na rota | `204` |
| `DELETE /delete_rascunho/{id}` | `Admin` ou `Editor` | GUID do procedimento na rota | `204` |

- A busca nas listas de procedimentos e rascunhos usa título ou descrição. `departamentoId` e `status` são filtros opcionais dos procedimentos. Para `User`, a lista é limitada a publicados e pedir explicitamente `Rascunho` gera `403`.
- O item de procedimento inclui `id`, `titulo`, `descricao`, `conteudo`, `autor` (`{id, nome}`), `atualizadoEm` e `status`. O detalhe adiciona `criadoEm` e `departamentos`, com `{id, nome}` por vínculo.
- O item de rascunho inclui `id` do procedimento, `titulo`, `descricao`, `autorId`, `autorNome`, `editorId`, `editorNome`, `atualizadoEm`, `possuiVersaoPublicada` e `podeDescartar`.
- `conteudo` é uma string. O editor atual envia JSON Tiptap serializado dentro da string. A SPA também renderiza Markdown legado. `departamentosIds` é um array com pelo menos um GUID de departamento existente.

### Baixar PDF

`GET /app/v1/procedimento/{id}/pdf` devolve `application/pdf` e `Content-Disposition: attachment` com o nome do procedimento sanitizado e a extensão `.pdf`. A resposta usa `Cache-Control: no-store`. A política CORS expõe `Content-Disposition` para que a SPA leia o nome do arquivo.

O endpoint aplica as mesmas permissões e seleciona a mesma versão que a leitura do procedimento. Devolve `401` sem sessão, `403` quando o perfil não pode ler um rascunho inicial, `404` quando o procedimento não existe ou está fora do escopo do usuário e `503` quando a geração está indisponível ou a capacidade está ocupada.

### Aprovação de procedimentos

| Método e sufixo em `/app/v1/procedimento` | Entrada | Permissão | Sucesso |
| --- | --- | --- | --- |
| `GET /{id}/aprovacao` | ID do procedimento | `procedimentos.consultar-edicao` | `200`, estado da revisão e dos departamentos |
| `POST /{id}/aprovacao/enviar` | `{versao, encaminhamento?}` | `procedimentos.atualizar` | `200`, nova rodada |
| `POST /{id}/aprovacao/decisao` | `{versao, aprovar, parecer}` | `procedimentos.aprovar` e nível Gestor ou Admin | `200`, estado atualizado |
| `POST /{id}/aprovacao/publicar` | `{versao}` | `procedimentos.atualizar` | `204` |

A consulta para edição e o estado da aprovação retornam `versao`. Use o valor da revisão exibida para enviar, decidir ou publicar. O salvamento exige `versao` para detectar edição concorrente. O detalhe retorna `podeEditar` e `podeExcluir`. A consulta de edição informa `possuiVersaoPublicada` e `podeAlterarDepartamentos`. Reprovar exige parecer de 1 a 2.000 caracteres após remover espaços das extremidades. A API retorna `409` para versão antiga, estado incompatível ou publicação sem cobertura vigente.

A primeira publicação mantém as opções anteriores. Admin pode enviar `Publicado` na criação ou na atualização de um rascunho inicial. Para revisar um procedimento publicado, salve com `Rascunho` e use a rota de aprovação. `encaminhamento` aceita `Aprovacao` (padrão para Editor e no envio inicial), `Autoaprovar` (Admin ou Gestor que editou a revisão, nos departamentos que representa) e `Admin` (encaminhamento exclusivo por Gestor). O estado informa `podeEnviar`, `podeAutoaprovar`, `podeEncaminharAdmin` e `somenteAdmin`. A publicação promove o conteúdo persistido depois de confirmar aprovação vigente de todos os departamentos.

## Mapas mentais

O Hub SignalR usa `/app/v1/hubs/mind-maps` com autenticação existente. A sala trabalha sobre a revisão ativa. Veja [contratos, eventos e códigos](mind-maps.md#colaboração-em-tempo-real).


O prefixo `/app/v1/mapamental` oferece consultas de publicados, catálogo paginado e gestão de revisões com controle de versão. Confira os [contratos HTTP de mapas mentais](mind-maps.md#contratos-rest). As rotas autenticadas `GET {id}/pdf` e `GET {id}/svg` baixam um snapshot autorizado. As duas aceitam `revisaoId` e `versao` para uma revisão editável. Veja os [parâmetros e códigos de exportação](mind-maps.md#exportação-png-e-pdf).

## Visibilidade de conteúdos

Use `GET /app/v1/conteudo/{tipo}/{id}/visibilidade` para consultar `{nivelMinimo, nivelMaximo, podeAlterar}` e `PUT` com `{nivelMinimo}` para aplicar a configuração imediatamente à publicação e aos rascunhos. Os tipos são `procedimentos`, `mapas-mentais` e `arquivos`. A API exige, respectivamente, `procedimentos.atualizar`, `mapas-mentais.atualizar-revisao` ou `arquivos.enviar`, além do acesso editorial ao conteúdo.

Valores de `nivelMinimo` são `0` para Leitor, `1` para Editor, `2` para Gestor e `3` para Admin. Os pedidos de criação de procedimento, mapa mental e arquivo aceitam o campo opcional. O valor padrão é Leitor. [Escopo e hierarquia](authentication.md#acesso-a-conteúdos)

## Imagens e arquivos

Prefixo `/app/v1/arquivo`.

| Método e sufixo | Acesso | Entrada | Sucesso |
| --- | --- | --- | --- |
| `POST /upload_image` | Sessão | Multipart `file` | `200`, `{url}` |
| `GET /image/{fileName}` | Sessão | Nome da imagem na rota | `200`, stream com MIME de imagem |
| `POST /upload_arquivo` | Sessão | Multipart `file`, `departamentoIds` (um campo por GUID) e `nivelMinimo` opcional | `200`, GUID do arquivo como string |
| `GET /get_arquivos` | Sessão | Query `page` (padrão 1), `search` e `departamentoId` opcionais | `200`, página de arquivos acessíveis |
| `GET /download_arquivo/{arquivoId}` | Sessão | GUID na rota | `200`, anexo `application/octet-stream` com nome do arquivo |
| `DELETE /delete_arquivo/{arquivoId}` | `Admin` | GUID na rota | `204` |

O item de arquivo inclui `id`, `nome`, `tipo`, `tamanhoBytes`, `criadoEm` e `departamentos` com `{id, nome}`. A busca usa nome ou tipo. Imagem e download aceitam requisições parciais (`206`).

Uploads vazios, grandes demais ou de tipo não aceito retornam `400` quando chegam ao controller. Imagens aceitam JPEG, PNG, WebP e GIF até 5 MiB. Arquivos aceitam `.txt`, `.cfg`, `.conf`, `.ini`, `.log`, `.json`, `.xml`, `.yaml`, `.yml`, `.csv`, `.pdf`, `.docx` e `.xlsx` até 50 MiB e requerem departamentos. Os endpoints de leitura e exclusão deste grupo retornam `404` quando o resultado esperado não está disponível. Na leitura, isso inclui arquivos ou imagens fora do escopo do usuário. Uma imagem enviada fica disponível ao remetente até ser vinculada. Depois, a URL exige acesso à versão do procedimento que contém a imagem.

## GMUD

Prefixo `/app/v1/gmud`. O processo, os papéis e as regras estão em [GMUD](gmud.md). **Gestor** indica `Admin` ou `Editor`. **Validador** é um gestor apontado na GMUD que não seja o solicitante, o responsável técnico nem um executor. **Quem executa** é o responsável técnico ou um executor apontado na GMUD, com qualquer perfil. Nas rotas abertas a qualquer sessão, o domínio confere o perfil e a marca de gerente do usuário e o vínculo com a GMUD, e responde `403` quando não conferem.

| Método e sufixo | Acesso | Entrada | Sucesso |
| --- | --- | --- | --- |
| `GET /get_gmuds` | Sessão | Query `page`, `search` (código ou título), `status`, `tipo`, `ambiente` (texto de `get_ambientes`), `departamentoImpactadoId`, `de` e `ate` | `200`, página de GMUDs |
| `GET /get_gmud_by_id/{id}` | Sessão | GUID na rota | `200`, detalhe com regras e ações do usuário |
| `GET /{id}/pdf` | Sessão com acesso ao detalhe | GUID na rota, qualquer status | `200`, PDF para download |
| `GET /get_usuarios` | Gestor | — | `200`, lista de `{id, nome, gestor, email, telefone, nivelGestor}` dos usuários ativos; `gestor` indica permissão efetiva de validação; `nivelGestor` identifica roles de nível `Gestor` para acompanhamento, sem conceder direitos operacionais; `email` e `telefone` (`null` se não cadastrado) preenchem o contato da comunicação |
| `GET /get_ambientes` | Sessão | — | `200`, lista de ambientes ativos (texto) |
| `POST /create_gmud` | Gestor | Formulário da GMUD e `gmudOrigemId` opcional (GMUD concluída corrigida por esta) | `201`, GUID da GMUD como string |
| `PUT /update_gmud` | Gestor (solicitante) | Formulário da GMUD mais `id` | `200`, GUID da GMUD como string |
| `DELETE /delete_gmud/{id}` | Gestor (solicitante) | GUID na rota | `204`; somente rascunho nunca enviado |
| `POST /{id}/enviar` | Gestor (solicitante) | — | `204` |
| `PUT /{id}/validacao` | Sessão (validador) | `{status, observacao}`: `DeAcordo` ou `NaoDeAcordo`; observação obrigatória em `NaoDeAcordo`. Aceito em `EmValidacao`. O último De acordo aprova a GMUD; Não de acordo a devolve para rascunho | `204` |
| `POST /{id}/cancelar` | Gestor (solicitante) | `{motivo}` obrigatório | `204` |
| `POST /{id}/iniciar_execucao` | Sessão (quem executa) | — | `204` |
| `PUT /{id}/passos/{passoId}` | Sessão (quem executa) | `{status}`: `Pendente`, `Feito`, `Pulado` ou `Falhou` | `204` |
| `PUT /{id}/comunicacoes/{comunicacaoId}` | Sessão (solicitante ou quem executa) | `{enviada}` | `204` |
| `POST /{id}/encerrar_execucao` | Sessão (quem executa) | `{fimReal, resultado, observacoes}`: `Sucesso`, `SucessoComRessalvas` ou `Revertida` | `204`; a GMUD vai para `ValidacaoExecucao` |
| `PUT /{id}/avaliacao` | Sessão (validador) | `{status, comentario}`: `SemRessalvas` ou `ComRessalvas`; comentário obrigatório. Aceito em `ValidacaoExecucao`. O último comentário conclui a GMUD (na emergencial, se o gerente já aprovou) | `204` |
| `POST /{id}/aprovar` | Sessão (usuário marcado como gerente, exceto o solicitante) | `{parecer}` opcional | `204`; só GMUD emergencial em execução ou em validação da execução. Conclui a GMUD se todos os validadores já comentaram |
| `POST /{id}/ocorrencias` | Sessão | `{tipo, descricao, departamentoId}`: `Problema`, `ImpactoAcimaDoPrevisto` ou `Outro`; setor opcional. Até 10 dias após a conclusão | `201`, GUID da ocorrência como string |

- O setor afetado da ocorrência usa `GET /app/v1/departamento/get_departamentos_para_procedimento` para gestores e `get_all_departamentos` para os demais usuários.
- O período da lista seleciona janelas previstas que se sobrepõem a `de`–`ate`. GMUDs sem data prevista ficam fora quando o filtro é usado. A lista é ordenada pela última atualização e tem oito itens por página.
- Datas são enviadas e devolvidas em ISO 8601 UTC (sufixo `Z`). Enums trafegam como texto.

### Catálogos e departamentos impactados

`GET /app/v1/gmud/catalogos` retorna as opções ativas em `ambientes` e `impactos`. `GET /app/v1/gmud/get_ambientes` mantém a lista de nomes e aceita `historico=true` para o filtro de registros existentes. Na gravação, `ambienteIds` tem precedência sobre `ambientesAfetados`, que continua aceito para clientes anteriores. `impactoOpcaoId` é opcional e deve corresponder aos campos `haveraIndisponibilidade` e `impactaClientes`. O detalhe inclui `ambientesSelecionados` e a referência com o nome registrado em `impactoOpcaoNome`.

Em `/app/v1/administracao/gmud/{tipo}`, com `tipo` igual a `ambiente` ou `impacto`, o Admin lista e cria opções com `GET` e `POST`. Use `PUT /{id}` para editar, `PUT /{id}/status` para definir `ativa` e `DELETE /{id}` para excluir. A API responde `409` para nome duplicado no catálogo ou exclusão de uma opção em uso.

O catálogo de consulta inclui `departamentos` com `id` e `nome` e `tipos` com `id`, `nome`, `descricao` e `ativa`. A lista e o detalhe incluem `tipoNome`. O detalhe inclui também `departamentosImpactados` com os IDs e nomes. Envie `departamentoImpactadoIds` na criação ou na edição. IDs repetidos são deduplicados e IDs inexistentes retornam `400`. Omitir ou enviar `null` na edição preserva os vínculos. Enviar `[]` remove todos os vínculos.

Em `/app/v1/administracao/gmud/tipos`, o Admin com `administracao.gerenciar-tipos-gmud` usa `GET` para listar, `PUT /{id}` com `{nome, descricao}` para editar e `PUT /{id}/status` com `{ativa}` para alterar a disponibilidade. Os IDs são `Normal` e `Emergencial`. Criação de GMUD ou troca para um tipo inativo retorna `400`. GMUDs já associadas podem manter o tipo durante a edição e seguir suas transições.

### Baixar PDF da GMUD

O endpoint `GET /app/v1/gmud/{id}/pdf` reutiliza a consulta de detalhe e exporta os dados persistidos. O PDF inclui o nome atual do tipo e os departamentos impactados. A resposta usa `application/pdf`, `Content-Disposition: attachment` e `Cache-Control: no-store`. O nome segue o código da GMUD ou o padrão `GMUD-rascunho-{id}.pdf`. Uma GMUD inexistente retorna `404` e a indisponibilidade da geração retorna `503`.

### Formulário da GMUD

```json
{
  "titulo": "Troca do roteador do site Centro",
  "tipo": "Normal",
  "prioridade": "Alta",
  "oQueSeraFeito": "Substituir o roteador de borda.",
  "justificativa": "Equipamento sem suporte do fabricante.",
  "protocolosIxc": ["123456"],
  "ambientesAfetados": ["INFRAESTRUTURA - POP", "SISTEMA - IXC"],
  "documentacoes": ["https://docs.exemplo.test/troca-roteador-centro"],
  "haveraIndisponibilidade": true,
  "duracaoIndisponibilidadeMinutos": 90,
  "impactaClientes": true,
  "quantidadeClientes": 120,
  "observacaoClientes": "Clientes corporativos do site Centro.",
  "risco": "Medio",
  "riscoExecucao": "O roteador novo não restabelecer as sessões BGP.",
  "riscoNaoImplementacao": "Uma falha sem suporte deixa o site Centro fora do ar.",
  "inicioPrevisto": "2026-12-20T05:00:00Z",
  "fimPrevisto": "2026-12-20T08:00:00Z",
  "deadline": "2026-12-20T09:00:00Z",
  "dataAlternativa": "2026-12-27T05:00:00Z",
  "precisaBackup": true,
  "backupResponsavel": "Equipe de redes",
  "backupEm": "2026-12-19T20:00:00Z",
  "responsavelTecnicoId": "44444444-4444-4444-8444-444444444444",
  "executorIds": ["55555555-5555-4555-8555-555555555555"],
  "validadorIds": ["22222222-2222-4222-8222-222222222222"],
  "gestorIds": ["77777777-7777-4777-8777-777777777777"],
  "recursosNecessarios": "Roteador novo, cabos e console serial.",
  "passosExecucao": [{"descricao": "Salvar a configuração atual", "responsavel": "Equipe de redes", "responsavelUsuarioId": "88888888-8888-4888-8888-888888888888"}],
  "comunicacoes": [
    {"parte": "Clientes do site Centro", "contato": "Central de atendimento", "canal": "Email", "momento": "Antes", "usuarioId": null},
    {"parte": "Fulano de Tal", "contato": "(00) 00000-0000", "canal": "WhatsApp", "momento": "Inicio", "usuarioId": "66666666-6666-4666-8666-666666666666"}
  ]
}
```

Valores aceitos: `tipo` `Normal` ou `Emergencial`; `prioridade` `Baixa`, `Media`, `Alta` ou `Critica`; `ambientesAfetados` só textos de `GET /get_ambientes` (repetidos são ignorados e a ordem segue a lista); `protocolosIxc` com até 50 caracteres cada (vazios e repetidos são ignorados); `documentacoes` com endereços absolutos `http` ou `https` de até 2048 caracteres cada (vazios e repetidos são ignorados); `gestorIds` liga gestores ativos com role de nível `Gestor` para acompanhamento, sem atribuir autorização operacional ou a marca **Gerente** da aprovação emergencial; `responsavelUsuarioId` opcional liga explicitamente o passo a um usuário ativo, mantendo `responsavel` como texto livre para externos e dados legados; `usuarioId` da comunicação opcional, ligando a parte a um usuário ativo da wiki (o `contato` continua sendo o texto enviado); `risco` `Baixo`, `Medio` ou `Alto`; `duracaoIndisponibilidadeMinutos` em minutos, múltiplo de 30 para enviar; `canal` `Email`, `Telefone`, `WhatsApp` ou `Chamado`; `momento` `Antes`, `Inicio`, `Fim` ou `Rollback`. Só o título é obrigatório para salvar o rascunho; as demais exigências são as regras de envio. A criação e a edição recusam com `400` ambientes fora da lista, responsável técnico, executor, usuário avisado na comunicação ou responsável cadastrado do passo que não seja usuário ativo, gestor envolvido que não tenha nível `Gestor`, link de documentação inválido e validador sem permissão efetiva de validação. Executores, validadores e gestores envolvidos repetidos são guardados uma vez.

### Detalhe

O detalhe traz todos os campos do formulário, com `solicitante`, `responsavelTecnico` e `aprovador` (gerente da emergencial) como `{id, nome}`, `executores[]` como `{id, nome}` no lugar de `executorIds` e `validadores[]` no lugar de `validadorIds`. Inclui também:

| Campo | Conteúdo |
| --- | --- |
| `codigo`, `status`, `aprovadoEm`, `parecerAprovacao`, `aprovacaoPendente` | Situação da GMUD. `codigo` é `null` até o primeiro envio |
| `gmudOrigem`, `correcoes[]` | `{id, codigo, titulo, status}` da GMUD corrigida e das GMUDs de correção |
| `inicioReal`, `fimReal`, `resultado`, `observacoesEncerramento`, `concluidaEm`, `ocorrenciasAte` | Encerramento e fim do prazo para ocorrências |
| `ocorrencias[]` | `id`, `tipo`, `descricao`, `departamento` (`{id, nome}` ou `null`), `registradaPor`, `registradaEm` |
| `gestoresEnvolvidos[]` | `{id, nome}` dos usuários ativos com role de nível `Gestor`, sem alteração das permissões operacionais |
| `validadores[]` | `id`, `usuario` (`{id, nome}`), `statusValidacao` (`Pendente`, `DeAcordo` ou `NaoDeAcordo`), `observacaoValidacao`, `validadoEm`, `statusAvaliacao` (`Pendente`, `SemRessalvas` ou `ComRessalvas`), `comentarioAvaliacao`, `avaliadoEm` |
| `passosExecucao[]` | `id`, `ordem`, `descricao`, `responsavel`, `responsavelUsuarioId`, `responsavelUsuario` (`{id, nome}` ou `null`), `status`, `executadoEm`, `executadoPor` |
| `comunicacoes[]` | `id`, `ordem`, `parte`, `contato`, `canal`, `momento`, `usuarioId`, `enviada`, `enviadaEm`, `enviadaPor` |
| `historico[]` | `id`, `acao` (inclui `AtribuicoesAlteradas` quando mudam atribuições), `papel` (`Solicitante`, `Gerente`, `ResponsavelTecnico`, `Executor` ou `Validador`), `statusAnterior`, `statusNovo`, `comentario`, `data`, `usuario` |
| `regrasEnvio[]`, `regrasValidacao[]`, `regrasEncerramento[]`, `regrasConclusao[]` | `{codigo, etapa, descricao, situacao, mensagem}`; `situacao` é `Ok`, `Erro`, `Alerta` ou `NaoAplicavel`. As de validação (V01) vêm em `EmValidacao`; as de encerramento (F), em `EmExecucao`; as de conclusão (C01, C02), em `EmExecucao` e `ValidacaoExecucao` |
| `acoes` | `podeEditar`, `podeExcluir`, `podeEnviar`, `podeCancelar`, `podeValidar`, `podeAprovarEmergencial`, `podeIniciarExecucao`, `podeRegistrarPassos`, `podeRegistrarComunicacoes`, `podeEncerrarExecucao`, `podeAvaliar`, `podeRegistrarOcorrencia` e `podeCriarCorrecao`, calculados para o usuário da sessão |

Status: `Rascunho`, `EmValidacao`, `Aprovada`, `EmExecucao`, `ValidacaoExecucao`, `Concluida` ou `Cancelada`.

O item da lista contém `id`, `codigo`, `titulo`, `tipo`, `prioridade`, `status`, `risco`, `inicioPrevisto`, `fimPrevisto`, `impactaClientes`, `quantidadeClientes`, `aprovacaoPendente`, `solicitante`, `responsavelTecnico`, `ambientesAfetados`, `quantidadeOcorrencias` e `atualizadoEm`.

### Erros da GMUD

| Código | Situação |
| --- | --- |
| `400` | Operação incompatível com o status, valor de enum desconhecido ou outro dado inválido (título acima de 120 caracteres, protocolo acima de 50, link de documentação que não seja `http` ou `https`, ambiente fora da lista, motivo vazio, Não de acordo sem motivo, comentário da execução vazio, ocorrência sem descrição ou fora do prazo), aprovação de gerente em GMUD normal ou já aprovada, correção de GMUD não concluída ou referência inexistente |
| `403` | Perfil insuficiente, usuário que não é validador apontado (inclusive solicitante e quem executa), aprovação sem a marca de gerente ou usuário sem vínculo com a operação na GMUD |
| `404` | GMUD inexistente |
| `409` | Conflito de concorrência ao gravar uma alteração. Atualize a página e repita a operação se ainda for aplicável. |
| `422` | Regra de bloqueio em erro. O Problem Details traz `detail` com as pendências e a extensão `regras` com todas as regras avaliadas |

```json
{
  "status": 422,
  "title": "A GMUD não atende às regras da etapa",
  "detail": "E05: O backup precisa ser feito antes do início da janela.",
  "regras": [
    {"codigo": "E05", "etapa": "Envio", "descricao": "Backup de dados com responsável e feito antes do início", "situacao": "Erro", "mensagem": "O backup precisa ser feito antes do início da janela."}
  ]
}
```

## Paginação

As listas paginadas usam `page` a partir de 1, a API normaliza valores inferiores a 1 e os tamanhos são fixados em oito itens. Respostas incluem `items`, `page`, `pageSize` e `totalItems`. No primeiro acesso, envie `page=1`.

## Erros e respostas HTTP

| Código | Origem |
| --- | --- |
| `400` | Binding inválido em `[ApiController]`, validações explícitas de upload, `ArgumentNullException` ou operação inválida da GMUD tratadas pelos handlers registrados |
| `401` | Challenge de autenticação em endpoint protegido sem sessão válida |
| `403` | Perfil insuficiente ou `UnauthorizedAccessException` tratada em `Program.cs`, incluindo credenciais inválidas e conta desativada no login |
| `404` | Resposta explícita de imagem ou arquivo indisponível, GMUD inexistente ou rota não encontrada, inclusive se uma restrição `:guid` não corresponder |
| `409` | `ConflictException`, usada em conflitos de gravação da GMUD e ao excluir um departamento que aparece em GMUDs |
| `422` | Regra de bloqueio da GMUD em erro |
| `500` | Falha não tratada pelo pipeline como erro de cliente |

O formato depende da origem da resposta. Binding e handlers registrados usam respostas do tipo Problem Details. Validações explícitas de upload podem devolver texto. Respostas vazias do controller podem passar pelo mapeamento de erros de `[ApiController]`. `Program.cs` registra os handlers de `ArgumentNullException`, `UnauthorizedAccessException`, `ConflictException` e das exceções da GMUD. As classes para `ArgumentException`, `InvalidOperationException` e `KeyNotFoundException` existem, mas não estão registradas no pipeline atual. Portanto, uma exceção dessas em um caso de uso não garante `400` ou `404`.

## Exemplos

Os exemplos usam dados fictícios e omitem o valor do cookie. Em chamadas protegidas, reaproveite a sessão emitida pelo login, como faz a SPA com Axios.

### Entrar e consultar perfil

```http
POST /app/v1/auth/sign_in
Content-Type: application/json

{"email":"editor@example.invalid","password":"<senha-local>"}
```

O login responde com `200 OK` e inclui `Set-Cookie`.

```json
{"id":"11111111-1111-4111-8111-111111111111","role":"Editor"}
```

Na mesma sessão, `GET /app/v1/auth/me` retorna o perfil.

```json
{"id":"11111111-1111-4111-8111-111111111111","nome":"Pessoa de Exemplo","role":"Editor","deveAlterarSenha":false}
```

### Criar um procedimento em rascunho

Substitua o GUID do departamento por um departamento existente no banco local.

```http
POST /app/v1/procedimento/create_procedimento
Content-Type: application/json

{
  "titulo": "Procedimento de exemplo",
  "descricao": "Descrição para desenvolvimento",
  "departamentosIds": ["22222222-2222-4222-8222-222222222222"],
  "conteudo": "{\"type\":\"doc\",\"content\":[{\"type\":\"paragraph\",\"content\":[{\"type\":\"text\",\"text\":\"Texto de exemplo.\"}]}]}",
  "status": "Rascunho"
}
```

A API responde com `201 Created` e o identificador como string JSON.

```json
"33333333-3333-4333-8333-333333333333"
```

## Central de notificações

Rotas autenticadas sob `/app/v1/notifications`. As respostas da central usam `Cache-Control: no-store`.

| Método e caminho | Resultado |
| --- | --- |
| `GET /notifications?page=1&size=20` | `200` com `items`, `unreadCount` e `hasNext`. A prévia usa `size=5`. O histórico aceita páginas a partir de 1, com 1 a 50 itens. Com `page=1&size=0`, consulta somente o contador e retorna `items: []` e `hasNext: false`. Parâmetros inválidos retornam `400`. |
| `PUT /notifications/{id}/read` | `204` após marcar uma entrega visível como lida. Repetir a ação preserva a data da primeira leitura. |
| `PUT /notifications/read-all` | `204` após marcar as entregas internas, visíveis e ainda não lidas, inclusive as de outras páginas. |
| `PUT /notifications/{id}/open` | `200` com `{ "path": "/rota-interna/..." }` após revalidar o recurso e marcar a entrega como lida. A rota de destino aplica sua própria autorização. |

Cada item tem `id` do evento, `createdAt` em UTC, `subject`, `preview` de até 240 caracteres, `isRead` e `canOpen`. A ordem é da mais recente para a mais antiga, com desempate pelo ID. O contador representa todo o histórico acessível no momento da consulta. Entregas alheias, suprimidas, pendentes ou fora do escopo atual retornam `404` nas operações individuais. Abrir uma entrega que não oferece rota também retorna `404`. Falhas de sessão e permissão retornam `401` ou `403`. Consulte a [matriz de permissões](permissions.md#central-de-notificações).

O hub autenticado em `/app/v1/hubs/notifications` é separado do hub de mapas mentais. Seu evento `NotificationsChanged` tem zero argumentos. Ao conectar ou reconectar, recupere o estado via GET.

## Saúde da API

`GET /app/v1/administracao/saude-api?hours=1` retorna métricas agregadas da instância da API. A janela aceita `1` (padrão) ou `24` horas. A API exige a role `Admin`, retorna `401` para sessão ausente, `403` para outros perfis e `400` para janela inválida. A resposta usa `Cache-Control: no-store`.

O JSON inclui `from` e `to` em UTC, `uptimeSeconds`, `process`, `traffic`, `endpoints` e `history`. Cada endpoint tem método, template de rota, contagem por código HTTP e resumo de volume, latência média, p95 aproximado, contagem e taxa percentual de 4xx e 5xx. O código `0` indica outros códigos agrupados por limite de armazenamento. O valor `null` indica latência ou amostra de processo indisponível. Cada ponto de `history` cobre um bloco de cinco minutos e inclui `averageCpuPercent`, `averageMemoryMiB`, `averageMs` e `p95Ms`. Campos sem amostras no bloco ficam em `null`. Uma resposta válida sinaliza que a API responde, e `process.mySqlAvailable` informa o resultado da última sondagem do MySQL. Veja os [limites da coleta](backend.md#observabilidade-da-api).

## OpenAPI

A API referencia `Microsoft.AspNetCore.OpenApi` e chama `AddOpenApi()`. O [pipeline atual](../RapidWiki.Backend/RapidWiki.Api/Program.cs) não mapeia `MapOpenApi()` nem configura Swagger UI. Use os [controllers](../RapidWiki.Backend/RapidWiki.Api/Controllers/) e os [requests e DTOs da Application](../RapidWiki.Backend/RapidWiki.Application/) como referência para conferir contratos.

## Recuperação de senha

| Método e rota pública | Corpo JSON | Resposta |
| --- | --- | --- |
| `POST /app/v1/auth/forgot-password` | `email` | 202 com `message` genérica para e-mail válido. 400 para formato inválido. |
| `POST /app/v1/auth/reset-password` | `email`, `token` Base64 URL e `password` | 204 com encerramento da sessão do navegador após sucesso. 400 com `code` igual a `invalid_reset_link` ou `password_policy` para as rejeições do fluxo. |

Ambas as rotas aplicam limite por IP (429) e aceitam até 8 KiB de corpo. O limite por conta na solicitação mantém a resposta 202 para preservar a privacidade da conta. A API pode enviar `Retry-After` com o prazo do limitador. Os dados do fragmento são enviados no corpo JSON exclusivamente na redefinição. [Fluxo e limites](authentication.md#recuperação-de-senha)


### Roles e permissões

`GET /app/v1/auth/roles` retorna `roles` (com `id`, `nome`, `nivel` e `permissoes`) e `catalogo` (chaves disponíveis para edição). `POST /app/v1/auth/create_role` recebe `roleName` e `nivel` e retorna o ID da role criada. O nível tem valor padrão `leitor`. `PUT /app/v1/auth/roles/{id}/permissions` recebe um array de chaves e substitui as permissões editáveis. As três permissões essenciais de sessão são preservadas. A atribuição da role usa o campo `role` pelo nome nas operações existentes de criação e edição de usuário. Essas operações de administração exigem a role nativa Admin e a permissão correspondente.

`GET /app/v1/auth/me` inclui `nivel` e `permissoes` para a interface. O servidor consulta a permissão persistida para decidir o acesso a cada operação.

## Mural de avisos

As rotas autenticadas de `/avisos` usam o prefixo `/app/v1`.

| Método e caminho | Operação |
| --- | --- |
| `GET /avisos` | Lista por `aba` (`Recentes`, `Historico`, `Gerenciar` ou `Pendentes`), com `busca`, `categoriaId`, `prioridade` e `pagina` opcionais. Retorna `itens`, `temProxima` e `categorias` acessíveis na aba. O histórico inclui todos os avisos publicados acessíveis. Em `Pendentes`, a conta vê as versões atuais que ainda precisa confirmar, inclusive de publicações antigas. A página começa em 1 e contém até 20 avisos. |
| `GET /avisos/{id}` | Retorna `resumo` com `versao`, `requerCiencia` e `cienciaPendente`, além de `conteudo`, `recursoPath` quando autorizado e `edicao` para quem pode editar. O detalhe inclui `destinatario` e `podeConsultarIndicadores`. |
| `GET /avisos/opcoes` | Retorna categorias ativas, departamentos, cargos do Identity e contas ativas com seus vínculos para compor o público. Requer Editor, Gestor ou Admin. |
| `POST /avisos` | Cria rascunho ou agenda a publicação. Retorna `201` com o ID e o endereço do detalhe. |
| `PUT /avisos/{id}` | Atualiza o aviso e o agendamento. Após a publicação, alterações de título, conteúdo ou prioridade geram uma versão imutável e uma notificação interna para o público original. Informe a versão atual em `versao`. Alterar apenas o recurso relacionado mantém a versão e a notificação anterior. |
| `POST /avisos/{id}/publicar` | Publica imediatamente. Repetir a publicação de um aviso publicado retorna `204` sem gerar nova entrega. |
| `PUT /avisos/{id}/fixacao` | Recebe `{ "fixado": true }` ou `false`. A fixação exige publicação e a autorização correspondente ao tipo de público. |
| `DELETE /avisos/{id}` | Exclui definitivamente apenas rascunhos e avisos agendados que ainda aguardam publicação. |
| `POST /avisos/{id}/versoes/{versao}/visualizar` | Registra a primeira visualização dessa versão pelo destinatário autenticado. |
| `PUT /avisos/{id}/versoes/{versao}/ciencia` | Confirma explicitamente a ciência da versão atual. Repetições preservam o primeiro registro. |
| `GET /avisos/{id}/versoes` | Lista as versões publicadas para o autor e demais usuários autorizados a consultar o acompanhamento. |
| `GET /avisos/{id}/versoes/{versao}/indicadores` | Retorna o texto da versão, totais, percentuais e a lista de destinatários com suas datas. `pagina` começa em 1, com até 20 pessoas por página. |
| `GET /avisos/{id}/destinatarios/{destinatario}/historico` | Retorna as datas da primeira visualização e da ciência dessa pessoa em todas as versões do aviso. |

A criação e a edição recebem `titulo`, `conteudo` em texto, `categoriaId`, `prioridade` (`Normal`, `Importante` ou `Urgente`), `publico`, `recursoTipo`, `recursoId`, `agendadoPara` e `requerCiencia` (opcional, com padrão `false`). O público inclui `geral` e quatro listas de IDs, `departamentos`, `cargos`, `incluidos` e `excluidos`. O recurso pode ser um `Procedimento` publicado ou uma `Gmud`. Envie `null` nos campos opcionais e um instante ISO 8601 com fuso para agendar. A data de publicação e a categoria registrada ficam disponíveis no detalhe após publicar.

Avisos automáticos aparecem publicados e com ciência obrigatória. O detalhe retorna `edicao: null`. O campo `recursoPath` usa a rota da SPA para procedimentos e mapas, ou o caminho de download relativo à base da API para arquivos (`/arquivo/download_arquivo/{id}`). Avisos automáticos de procedimentos exigem acesso atual ao procedimento para listagem, detalhe e ciência. Nos demais avisos, a API omite o link quando a conta perde acesso ao recurso. A notificação abre o detalhe do aviso após revalidar o acesso atual.

Conteúdo de avisos fora do escopo retorna `404`. Ações reservadas para determinado perfil retornam `403`. Retornam `409` as tentativas de excluir um publicado, trocar sua categoria, seu público ou a exigência de ciência, enviar uma revisão sem a versão atual ou confirmar pela primeira vez uma versão desatualizada. A confirmação também retorna `409` quando o aviso não solicita ciência. As rotas de ciência revalidam a conta e o pertencimento à coorte. As rotas de acompanhamento retornam `404` fora do escopo e omitem IP e User-Agent. Categoria inativa na publicação, público vazio e dados inválidos retornam `400`. [Regras de acesso](authentication.md#mural-de-avisos)

### Versões publicadas

`GET /app/v1/procedimento/{id}/versoes` e `GET /app/v1/mapamental/{id}/versoes`
retornam até 20 versões visíveis em ordem decrescente, com número, data UTC e
publicador. Use `antesDe` com o último número recebido para avançar.
Versões capturadas na migração retornam `legado: true` e `capturadoEm` em UTC,
com `publicadoEm`, `publicadorId` e `publicador` nulos. Nas publicações
regulares, `legado` é falso e `capturadoEm` é nulo.

Acrescente `/{numero}` para consultar título, descrição, autor, departamentos,
visibilidade, aprovações e conteúdo da publicação. O detalhe de procedimento
retorna o conteúdo em `conteudo`. O de mapa retorna o documento em `mapa`, com
os vínculos de procedimento filtrados pelas permissões vigentes. A API exige
acesso tanto à publicação atual quanto à versão consultada.

### Atividades de conteúdo

`GET /app/v1/procedimento/{id}/atividades` e `GET /app/v1/mapamental/{id}/atividades`
retornam `itens` com até 20 eventos, do mais recente para o mais antigo.
Passe o valor de `proximoAntesDe` em `antesDe` para avançar. Um cursor nulo
indica a última página. Um conteúdo acessível sem eventos retorna a lista vazia.

Cada item contém `id`, `atorId`, `ator`, `ocorridoEm` em UTC, `acao`,
`revisaoId` quando aplicável, `versao` do conteúdo e `numeroPublicacao` quando
já existe publicação numerada. O rascunho inicial de procedimento usa o
identificador do próprio procedimento como `revisaoId`. `metadados` informa,
conforme a ação, os campos editados, as quantidades de departamentos adicionados
e removidos, os níveis de visibilidade ou os dados da decisão de aprovação.
O parecer permanece na API de aprovação. A criação importada mantém o
autor e o horário originais, traz `legado: true` e usa os departamentos da
migração para controle de acesso. A criação legada aparece após os eventos
registrados pelo fluxo normal.

A API exige permissão de consulta ou de consulta para edição e aplica o
escopo atual e o escopo registrado no evento. A leitura da publicação inclui os
eventos públicos. As atividades de rascunhos, decisões e alterações de acesso
exigem consulta autorizada para edição. O fluxo de aprovação também permite a
consulta a gestores com acesso à revisão submetida. Um conteúdo indisponível
retorna 404 e a falta das duas permissões de consulta retorna 403.
