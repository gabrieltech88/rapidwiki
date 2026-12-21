# GMUD — Gestão de Mudanças

A GMUD registra cada mudança em rede, infraestrutura, telefonia ou sistemas antes de ser executada: o que será feito, quais ambientes e clientes podem ser afetados, os riscos, o plano e quem executa. Validadores apontados na GMUD concordam com o plano antes da execução e comentam a execução depois dela. Concluída, a GMUD guarda o resultado e as ocorrências percebidas nos dias seguintes. O objetivo é tirar o combinado da conversa, deixar o impacto visível para todos os departamentos e permitir medir a qualidade das mudanças.

O módulo é uma versão enxuta do briefing original de GMUD. Foram mantidos a janela com deadline, a data alternativa, o plano de execução, a validação antes e depois da execução e a lista de comunicação. Ficaram de fora comitês, aprovação por gestor na GMUD normal, plano de rollback, matriz de risco P × I, cadastros administráveis e prazos configuráveis.

## Situação da implementação

| Etapa | Conteúdo | Situação |
| --- | --- | --- |
| 1 | Domínio, regras de validação, testes, persistência e migration `AddGmud` | Concluída |
| 2 | Casos de uso e API (veja [API](api.md#gmud)), incluindo validação, ocorrências e GMUD de correção | Concluída |
| 3 | Telas de lista, formulário e detalhe (veja [Frontend](frontend.md#gmud)) | Concluída |
| 4 | Execução, validação da execução, ocorrências, correção e histórico na tela de detalhe | Concluída |
| 5 | Revisão do fluxo: validação sem gestor, validação da execução, gerente para a emergencial, prioridade, risco da não implementação, protocolos IXC e ambientes afetados | Concluída |
| 6 | Validadores e executores apontados na GMUD no lugar dos setores impactados, risco da execução, possível impacto em clientes com observação, duração em blocos de 30 minutos, data alternativa e remoção do rollback e da mitigação | Concluída |
| 7 | Ambiente `NOC - ATENDIMENTO`, links de documentação, telefone opcional no cadastro de usuário e usuário da wiki avisado na comunicação, com o contato preenchido pelo cadastro | Concluída |
| Exportação | PDF individual disponível no detalhe da GMUD | Concluída |
| Depois | Anexos, alerta de janelas sobrepostas, notificações por e-mail e indicadores | Fora do escopo atual |

### Pontos em aberto

Decisões tomadas na implementação que ainda precisam de confirmação do proprietário:

- **Quem não valida:** o solicitante, o responsável técnico e os executores não podem ser validadores da GMUD (regra E02). A tela de formulário já os tira da lista de validadores.
- **Quem opera a execução:** só o responsável técnico e os executores iniciam, registram passos e encerram a execução. Os validadores deixaram de operar a execução, que era o que acontecia com os setores.
- **Validador:** perfil `Editor` ou `Admin`. O `Admin` foi incluído por ter mais permissões que o `Editor`.
- **Risco da execução** é obrigatório para enviar, como o risco da não implementação. O nível de risco (Baixo, Médio, Alto) não muda nenhuma regra desde que o rollback e a mitigação saíram.
- **Data alternativa** é opcional e precisa ser depois do início previsto. Ela não tem fim nem deadline próprios.
- **Observação sobre clientes** é opcional; a quantidade estimada continua obrigatória quando a GMUD pode impactar clientes.
- **Duração da indisponibilidade:** a tela oferece de 0h30 a 24h, em blocos de 30 minutos.
- **Rollback:** o resultado **Revertida** no encerramento e o momento de comunicação **Rollback** continuam existindo, porque uma mudança ainda pode ser desfeita. Saíram o critério, o tempo e os passos de rollback.
- **Recursos necessários para implementação** é opcional e fica no bloco Equipe responsável. É copiado para a GMUD de correção.
- **Filtro da lista:** o filtro por setor virou filtro por ambiente afetado.
- **Não de acordo** devolve a GMUD para Rascunho e zera a validação de todos os validadores.
- **Prioridade** usa Baixa, Média, Alta e Crítica, com Média como padrão; não altera regras nem prazos.
- O catálogo inicial preserva os ambientes usados nas GMUDs anteriores.
- O status **Reprovada** não existe: sem gestor, não há quem reprove. Para desistir, o solicitante cancela.

## Papéis

| Papel | Quem é | Pode |
| --- | --- | --- |
| Solicitante | Usuário `Editor` ou `Admin` que criou a GMUD | Editar em Rascunho ou Aprovada, enviar para validação, cancelar, excluir rascunho nunca enviado e marcar comunicações enviadas |
| Validador | `Editor` ou `Admin` apontado na GMUD, que não seja o solicitante, o responsável técnico nem um executor | Dar **De acordo** ou **Não de acordo** com o plano e comentar a execução |
| Responsável técnico | Usuário da wiki escolhido na GMUD, com qualquer perfil | Iniciar a execução, registrar passos e comunicações e encerrar a execução |
| Executor | Usuário da wiki apontado na GMUD, com qualquer perfil: os envolvidos diretamente na manutenção | O mesmo que o responsável técnico |
| Gestor envolvido | Usuário ativo com uma role de nível **Gestor**, apontado para acompanhamento e ciência | Ser identificado como participante, sem receber autorização operacional por esse vínculo |
| Gerente da emergencial | Usuário com a marca **Gerente** no cadastro (veja [Autenticação](authentication.md)); é uma marca independente do nível da role | Aprovar a GMUD emergencial depois da execução |
| Qualquer usuário | Todo usuário autenticado | Consultar todas as GMUDs e registrar ocorrências até 10 dias após a conclusão |

Os validadores são escolhidos pelo solicitante no formulário. Cada um responde por si: a GMUD só é aprovada quando todos dão De acordo e só é concluída quando todos comentam a execução. Enquanto a GMUD espera, a tela de detalhe mostra quem ainda não respondeu, para o solicitante cobrar fora da wiki.

O solicitante não valida a própria GMUD: sem aprovação de gestor, isso seria aprovar o próprio pedido. Pela mesma razão, quem executa a mudança (responsável técnico e executores) não valida a GMUD que executa, mas pode validar outras. O vínculo como gestor envolvido é somente para acompanhamento e ciência; não adiciona a pessoa aos validadores, executores nem ao aprovador da GMUD emergencial. A role de nível Gestor não é a marca **Gerente** usada na aprovação emergencial.

A auditoria deixa claro quem fez cada coisa: o histórico guarda o usuário e o **papel** (Solicitante, Validador, Responsável técnico, Executor ou Gerente) de cada ação, e cada passo, comunicação, validação e comentário guarda quem registrou e quando.

O perfil de quem cria e edita GMUD (`Editor` ou `Admin`) é conferido pela API. Ao salvar, a aplicação confere se o responsável técnico, executores, responsáveis de passos ligados a contas e destinatários da comunicação são usuários ativos; os validadores precisam ter permissão efetiva de validação, e os gestores envolvidos precisam ser usuários ativos com role de nível `Gestor`. Ao validar, o domínio confere de novo o perfil da sessão e o vínculo com a GMUD, e responde `403` quando não conferem. O texto de responsável dos passos continua obrigatório e livre para equipes ou terceiros; somente a escolha explícita de uma conta cria a referência, sem inferência pelo nome.

## Fluxo de status

```mermaid
stateDiagram-v2
    [*] --> Rascunho
    Rascunho --> EmValidacao: Enviar (Normal)
    Rascunho --> EmExecucao: Iniciar execução (Emergencial)
    EmValidacao --> Aprovada: Último validador De acordo
    EmValidacao --> Rascunho: Validador Não de acordo (motivo)
    Aprovada --> EmValidacao: Editar
    Aprovada --> EmExecucao: Iniciar execução
    EmExecucao --> ValidacaoExecucao: Encerrar execução
    ValidacaoExecucao --> Concluida: Último validador comenta (e gerente aprovou, na emergencial)
    Rascunho --> Cancelada: Cancelar (motivo)
    EmValidacao --> Cancelada: Cancelar (motivo)
    Aprovada --> Cancelada: Cancelar (motivo)
    Concluida --> [*]: 10 dias para ocorrências
    Cancelada --> [*]
```

| Transição | Quem | Condição |
| --- | --- | --- |
| Rascunho → Em validação | Solicitante | Tipo Normal; regras de envio sem erro. Gera o código no primeiro envio |
| Rascunho → Em execução | Responsável técnico ou executor | Tipo Emergencial; regras de envio sem erro. Gera o código e deixa a aprovação do gerente pendente |
| Em validação → Aprovada | Validador | Automática quando o último validador registra De acordo (V01) |
| Em validação → Rascunho | Validador | Não de acordo com motivo. O código é mantido e todas as validações são zeradas |
| Aprovada → Em validação | Solicitante | Ao salvar alterações. Regras de envio sem erro; o tipo não pode mudar; as validações são zeradas |
| Aprovada → Em execução | Responsável técnico ou executor | Registra o início real |
| Em execução → Validação da execução | Responsável técnico ou executor | Regras de encerramento sem erro. Registra fim real, resultado e observações |
| Validação da execução → Concluída | Validador ou gerente | Automática quando as regras de conclusão (C01, C02) não têm erro. Registra a data de conclusão |
| Rascunho, Em validação ou Aprovada → Cancelada | Solicitante | Motivo obrigatório |

### Validação do plano

Enquanto a GMUD está em validação, cada validador registra **De acordo** ou **Não de acordo** com o plano. Não há aprovação de gestor na GMUD normal: quando o último validador fica De acordo, a GMUD passa para Aprovada. Um validador pode mudar de posição enquanto a GMUD estiver em validação; vale o último registro.

No primeiro **Enviar para validação** de uma GMUD normal, a RapidWiki registra um e-mail para cada validador designado. A mensagem informa o código, o título, o solicitante, a validação pendente e o início previsto em horário de Brasília, quando disponível. O link abre o detalhe da GMUD e retoma esse destino depois do login. A entrega confere a conta ativa, a permissão de consulta e a validação ainda pendente para o destinatário. O registro ocorre no primeiro encaminhamento explícito. Rascunhos, edições, reenvios e o fluxo emergencial ficam fora desse disparo.

**Não de acordo** exige o motivo e devolve a GMUD para Rascunho, com o motivo no histórico. Todas as validações são zeradas, porque o plano vai mudar e os validadores precisam concordar de novo. Editar uma GMUD aprovada também a devolve para validação e zera as posições.

### Validação da execução

Encerrada a execução, cada validador comenta como ela foi, **Sem ressalvas** ou **Com ressalvas**. O comentário é obrigatório. Quando todos comentam, a GMUD é concluída automaticamente. Um validador pode refazer o comentário enquanto a GMUD não for concluída.

### GMUD emergencial

A GMUD emergencial não passa pela validação prévia: o responsável técnico ou um executor inicia a execução direto do rascunho, depois de cumprir as regras de envio, que também exigem validadores. Ela fica com **aprovação pendente** até que um **gerente** (usuário marcado no cadastro) registre a aprovação posterior, durante a execução ou na validação da execução. O solicitante não aprova a própria GMUD, mesmo sendo gerente (A01).

Depois do encerramento, os validadores comentam a execução como na GMUD normal. A emergencial só é concluída quando todos os validadores comentaram **e** um gerente aprovou (C01 e C02), na ordem em que acontecerem.

### Ocorrências após a conclusão

Uma GMUD concluída aceita **ocorrências** por até **10 dias corridos** a partir da conclusão. Qualquer usuário autenticado registra uma ocorrência com o tipo (Problema, Impacto acima do previsto ou Outro), a descrição e, opcionalmente, o setor afetado (departamento da wiki). A ocorrência guarda quem registrou e quando e não pode ser editada nem excluída.

Não há status de tratamento: a ocorrência serve para medir a qualidade das mudanças. Muitas GMUDs concluídas com ocorrências indicam que o planejamento ou a execução precisam melhorar, e as descrições permitem analisar o porquê. O resultado registrado no encerramento não muda. Passados os 10 dias, a GMUD continua com o status Concluída, mas está encerrada definitivamente e não aceita mais ocorrências.

### GMUD de correção

Quando um problema exige uma nova mudança planejada, um `Editor` ou `Admin` cria uma **GMUD de correção** a partir de uma GMUD concluída. A nova GMUD passa pelo fluxo normal e guarda a referência à original; a original lista as correções. Só GMUDs concluídas podem ter correções, e o vínculo é definido na criação. O formulário copia da original prioridade, protocolos IXC, ambientes, impacto, responsável técnico, executores, validadores, recursos necessários e comunicação. A documentação não é copiada, porque é própria de cada mudança.

### Histórico e código

Toda transição, edição, validação e comentário fica no histórico com usuário, papel, data e hora, status anterior, status novo e comentário (motivo, posição ou parecer). A criação e as edições também registram as atribuições alteradas de gestores envolvidos e responsáveis dos passos.

O código segue o formato `GMUD-AAAA-NNNN`, sequencial dentro do ano no fuso `America/Sao_Paulo`, e só é atribuído no envio (ou no início da execução da emergencial). O MySQL serializa a reserva pelo ano em GmudSequencias. A reserva, a mudança de status e o histórico são confirmados na mesma transação. A migration inicializa cada ano pelo maior número já atribuído. O índice único do código continua protegendo a unicidade. Um rascunho que nunca foi enviado não consome número e pode ser excluído. Depois do primeiro envio, a GMUD só pode ser cancelada.

## Campos

| Bloco | Campos |
| --- | --- |
| Identificação | Código, status e solicitante automáticos · título (até 120 caracteres) · tipo (Normal ou Emergencial) · prioridade (Baixa, Média, Alta, Crítica) · protocolos IXC (nenhum ou vários, até 50 caracteres cada) · GMUD de origem, quando for correção |
| Descrição | O que será feito · justificativa · **ambientes afetados**, um ou mais do catálogo · **documentação**: links `http` ou `https`, quantos forem necessários, opcional |
| Impacto | Haverá indisponibilidade? e duração estimada em horas, em blocos de 30 minutos (gravada em minutos) · **pode impactar clientes?**, quantidade estimada e observação |
| Equipe responsável | Responsável técnico (usuário da wiki) · **executores**: usuários da wiki envolvidos diretamente na manutenção · **validadores**: `Editor` ou `Admin` que validam o plano e comentam a execução · **recursos necessários para implementação**: o material necessário, em texto livre e opcional |
| Risco | Nível (Baixo, Médio ou Alto) · **risco da execução da mudança** (o que se corre durante a mudança) · risco da não implementação |
| Janela | Início previsto · fim previsto · deadline (limite para tudo estar de volta ao normal) · **data alternativa (backup)**: data já agendada e comunicada para o caso de a mudança não ocorrer no início previsto · backup de dados? com responsável e data/hora |
| Plano de execução | Passos ordenados com descrição (texto longo, com quebras de linha) e responsável em texto (aceita terceiros); opcionalmente, cada passo pode apontar explicitamente para uma conta ativa da wiki, sem inferência pelo nome. Na execução: status (Feito, Pulado, Falhou), horário e usuário que registrou |
| Acompanhamento | Gestores envolvidos com nível da role `Gestor`, identificados separadamente dos validadores e da marca **Gerente** da GMUD emergencial |
| Comunicação | Partes a comunicar: parte, contato, canal (E-mail, Telefone, WhatsApp, Chamado) e momento (Antes, Início, Fim, Rollback). A parte pode ser um **usuário da wiki**, escolhido por pesquisa: o contato vem do cadastro conforme o canal (e-mail no E-mail, telefone no Telefone e no WhatsApp) e fica gravado como texto, editável. Na execução: enviada, quando e por quem |
| Validação | Por validador. Antes da execução: posição (De acordo, Não de acordo), observação e data. Depois: comentário (Sem ressalvas, Com ressalvas) e data |
| Aprovação do gerente | Só na emergencial: gerente, data/hora e parecer |
| Encerramento | Início real (automático) · fim real · resultado (Sucesso, Sucesso com ressalvas, Revertida) · observações e lições aprendidas · data de conclusão (automática) |
| Ocorrências | Tipo, descrição, setor afetado (opcional), quem registrou e quando |

Ambientes iniciais do catálogo:

`COMERCIAL - PAGAMENTOS` · `INFRAESTRUTURA - BACKBONE` · `INFRAESTRUTURA - CLIENTES` · `INFRAESTRUTURA - POP` · `NOC - ATENDIMENTO` · `REDE INTERNA - BASE` · `REDE INTERNA - POP` · `RESIDENCIAL - CLIENTES` · `SERVIDORES` · `SISTEMA - IXC` · `SISTEMA - WEBCHAT` · `SISTEMA - TIQUETAQUE` · `SISTEMA - POWERBI` · `SISTEMA - TRELLO` · `SISTEMA - WIKI` · `SISTEMA - ZABBIX`

## Catálogos de ambientes e impacto

Em **Administração > GMUD**, o Admin gerencia os ambientes e as opções de impacto. É possível criar, editar, desativar, reativar e excluir opções sem referências. O formulário oferece opções ativas. Ao editar uma GMUD, as seleções históricas ainda podem ser mantidas ou removidas. Correções copiam apenas ambientes ativos.

Uma opção de impacto preenche as escolhas de indisponibilidade e impacto aos clientes. O preenchimento manual continua disponível. Alterar um desses campos manualmente desvincula a opção. A duração em blocos de 30 minutos, a quantidade e a observação de clientes e as regras de comunicação continuam no fluxo existente. Os tipos Normal e Emergencial mantêm suas regras atuais.

Os nomes registrados em cada GMUD são preservados quando o catálogo muda. A lista de GMUDs oferece também nomes históricos no filtro de ambiente.

## Tipos e departamentos impactados

Em **Administração → Catálogos de GMUD → Tipos de GMUD**, o Admin pode consultar, renomear, descrever, desativar e reativar os tipos Normal e Emergencial. O nome exibido acompanha o catálogo, inclusive em registros existentes e no PDF. Os identificadores e as transições continuam no domínio. Um tipo desativado sai das opções para novas GMUDs e continua válido para os registros que já o utilizam. Correção continua vinculada à GMUD concluída de origem.

O solicitante pode selecionar vários departamentos na seção **Impacto** ao criar ou editar uma GMUD nos estados permitidos. O detalhe, o PDF e o filtro da listagem usam esses vínculos. A leitura e a exportação seguem as permissões globais da GMUD. O histórico registra os nomes adicionados e removidos. O **Setor afetado** de uma ocorrência continua sendo um vínculo próprio da ocorrência.

## Notificações automáticas

A central individual e o e-mail usam a mesma outbox. Cada evento tem um público de contas cadastradas, com uma entrega por conta e canal. O Admin ativo com acesso à GMUD também recebe cada evento na central. A conta, o acesso atual e o e-mail cadastrado são conferidos na entrega. O aviso inclui a identificação da GMUD e link para o detalhe. Os contatos manuais da lista de comunicação continuam disponíveis para a operação da janela.

| Evento | Destinatários |
| --- | --- |
| Envio ou reenvio para validação | Validadores e gestores envolvidos, incluindo o solicitante quando tem nível Gestor |
| Devolução para ajustes | Solicitante |
| Atribuição ou disponibilidade de passo | Conta cadastrada como responsável pelo passo. Na abertura da execução todos os passos pendentes ficam disponíveis |
| Aprovação, lembretes, início, encerramento, conclusão e cancelamento de GMUD já encaminhada | Participantes e membros dos departamentos impactados |
| Validação final pendente | Validadores pendentes |
| Alteração após aprovação e retorno à validação | Participantes e membros dos departamentos impactados do plano anterior e do plano atualizado |

O grupo de participantes inclui solicitante, validadores, responsável técnico, executores, gestores envolvidos, aprovador da emergencial, responsáveis de passos e destinatários cadastrados na lista de comunicação. Os membros são resolvidos quando o evento é registrado na outbox. A união com os participantes resulta em uma entrega por evento, conta e canal, inclusive quando a conta pertence a vários departamentos. Rascunhos ainda não encaminhados ficam fora da matriz. Edições em rascunho entram no próximo envio.

A aprovação agenda os lembretes de 1 dia e 1 hora antes de janelas futuras. Prazos já vencidos na aprovação são ignorados. Alterações que devolvem a GMUD para validação invalidam os lembretes anteriores, e uma nova aprovação agenda os da janela atual. Início e cancelamento também invalidam lembretes pendentes. Agendamentos sobrevivem ao reinício e expiram no início previsto. O envio inicial da #44 usa o próprio evento de validação da matriz, inclusive nos reenvios. E-mails atrasados de ciclos encerrados são suprimidos. As aprovações já gravadas antes desta mudança passam a agendar lembretes quando houver uma nova aprovação.


## Regras de validação

As regras ficam em [`GmudRegras`](../RapidWiki.Backend/RapidWiki.Domain/Gmuds/GmudRegras.cs), uma função por regra, e são executadas pelo domínio em cada transição. Cada regra devolve `Ok`, `Erro`, `Alerta` ou `NaoAplicavel` com a mensagem do que corrigir. Somente `Erro` bloqueia a transição. Quando uma transição é recusada, a lista completa de regras avaliadas acompanha o erro.

| Código | Etapa | Regra | Tipo |
| --- | --- | --- | --- |
| E01 | Envio | Título, o que será feito, justificativa, risco da execução, risco da não implementação e pelo menos um ambiente afetado preenchidos. Protocolo IXC é opcional | Bloqueio |
| E02 | Envio | Pelo menos um validador; nenhum validador pode ser o solicitante, o responsável técnico ou um executor. Validadores repetidos são guardados uma vez | Bloqueio |
| E03 | Envio | Indisponibilidade exige duração em blocos de 30 minutos; possível impacto em clientes exige quantidade | Bloqueio |
| E04 | Envio | Início < fim ≤ deadline, todos preenchidos; data alternativa, quando informada, depois do início previsto | Bloqueio |
| E05 | Envio | Com backup de dados: responsável e data/hora, antes do início | Bloqueio |
| E06 | Envio | Pelo menos um passo de execução; todo passo com descrição e responsável | Bloqueio |
| E07 | Envio | Responsável técnico definido | Bloqueio |
| E08 | Envio | Toda comunicação com parte, canal e momento; possível impacto em clientes exige pelo menos uma comunicação | Bloqueio |
| V01 | Validação | Todos os validadores De acordo (mostra quantos já estão e o nome de quem falta) | Painel; a aprovação é automática |
| A01 | Aprovação | O solicitante não aprova a própria GMUD emergencial | Bloqueio |
| F01 | Encerramento | Fim real e resultado preenchidos; fim real depois do início real; observações quando o resultado não for Sucesso | Bloqueio |
| F02 | Encerramento | Todo passo de execução com status | Bloqueio |
| F03 | Encerramento | Comunicações previstas marcadas como enviadas (as de momento Rollback só contam se a GMUD foi revertida) | Alerta |
| C01 | Conclusão | Todos os validadores comentaram a execução (mostra o nome de quem falta) | Condição para concluir |
| C02 | Conclusão | Emergencial aprovada por um gerente (não se aplica à normal) | Condição para concluir |

Quem pode validar ou comentar não é uma regra do painel: a recusa vem como `403` com a explicação (solicitante, quem executa, usuário não apontado como validador ou sem perfil `Editor`/`Admin`).

Outras recusas geram `GmudOperacaoInvalidaException`: status incompatível com a operação, título acima de 120 caracteres, protocolo acima de 50 caracteres, ambiente fora da lista, motivo de cancelamento vazio, Não de acordo sem motivo, comentário da execução vazio, aprovação de gerente em GMUD normal ou já aprovada, ocorrência sem descrição ou fora do prazo, correção de GMUD não concluída e, ao salvar, responsável técnico ou executor inativo e validador inativo ou sem perfil `Editor`/`Admin`.

## Exportação PDF

Na página de detalhes, **Exportar PDF** baixa a GMUD em qualquer status, conforme a permissão de leitura. A API consulta os dados persistidos e monta um documento A4 com a identidade da Rapid Fibra, texto selecionável, tabelas com cabeçalhos repetidos e páginas numeradas. As datas usam o horário de Brasília. O arquivo usa o código da GMUD. Rascunhos sem código usam o identificador no nome do arquivo.

## Código e persistência

| Camada | Onde |
| --- | --- |
| Domain | [`Entities/Gmud.cs`](../RapidWiki.Backend/RapidWiki.Domain/Entities/Gmud.cs) e entidades filhas `GmudValidador`, `GmudExecutor`, `GmudGestorEnvolvido`, `GmudPasso`, `GmudComunicacao`, `GmudHistorico` e `GmudOcorrencia`; marca `Gerente` em [`Usuario`](../RapidWiki.Backend/RapidWiki.Domain/Entities/Usuario.cs); enums em [`Enums/GmudEnums.cs`](../RapidWiki.Backend/RapidWiki.Domain/Enums/GmudEnums.cs); regras, ator, ambientes, ações por usuário, dados de entrada e exceções em [`Gmuds/`](../RapidWiki.Backend/RapidWiki.Domain/Gmuds/) |
| Application | Casos de uso em [`Gmud/`](../RapidWiki.Backend/RapidWiki.Application/Gmud/), contrato do formulário em `GmudFormulario`, detalhe em `GmudMapper`, montagem do ator e conferência das pessoas em `GmudSuporte` |
| Api | [`GmudController`](../RapidWiki.Backend/RapidWiki.Api/Controllers/GmudController.cs) e [`GmudExceptionHandler`](../RapidWiki.Backend/RapidWiki.Api/ExceptionHandlers/GmudExceptionHandler.cs) |
| Infrastructure | [`GmudRepository`](../RapidWiki.Backend/RapidWiki.Infrastructure/Persistence/Repositories/GmudRepository.cs), mapeamento em `ConfigurarGmud` no [`RapidWikiDbContext`](../RapidWiki.Backend/RapidWiki.Infrastructure/Persistence/RapidWikiDbContext.cs) e migration `AddGmud` |
| Testes | [`RapidWiki.Tests/Gmuds/`](../RapidWiki.Backend/RapidWiki.Tests/Gmuds/): um caso que passa e um que falha para cada regra, além do fluxo de status, das permissões de validador, executor e gerente, das ocorrências, das correções e das ações exibidas (`GmudAcoes`) |

`Gmud` é o único ponto de mudança de status. Seus métodos (`Enviar`, `RegistrarValidacao`, `Cancelar`, `IniciarExecucao`, `EncerrarExecucao`, `RegistrarAvaliacao`, `AprovarEmergencial`, `Atualizar`, `RegistrarOcorrencia`) conferem o status atual, o usuário, os prazos e as regras antes de alterar a entidade. Os casos de uso não alteram o status diretamente. A versão da GMUD é um token de concorrência do EF Core e avança também com alterações nas coleções. Validação, avaliação e aprovação emergencial carregam a GMUD sob bloqueio de linha para que cada decisão considere o que a anterior confirmou. O conflito de gravação retorna HTTP 409 e pede que o usuário atualize a página. Ao editar, as listas filhas (executores, validadores, passos e comunicações) são substituídas pelos dados recebidos.

As operações que dependem de quem age recebem um [`AtorGmud`](../RapidWiki.Backend/RapidWiki.Domain/Gmuds/AtorGmud.cs): id, perfil `Editor`/`Admin` (da sessão) e marca de gerente (do cadastro). A aplicação monta o ator a cada requisição, então a marca de gerente vale na hora; mudança de perfil vale no próximo login, como no resto da wiki.

O prazo de 10 dias para ocorrências é a constante `Gmud.PrazoOcorrenciasDias`, e o bloco da duração da indisponibilidade é `Gmud.BlocoIndisponibilidadeMinutos`.

As datas da GMUD são gravadas em UTC. O domínio trata datas sem fuso como UTC, e um conversor no mapeamento marca como UTC os valores lidos do MySQL, para que a API os serialize com o sufixo `Z`. O frontend deve enviar as datas em ISO 8601 com fuso e exibi-las no horário local.

O modelo de dados está em [Banco de dados](database.md#gmud).
