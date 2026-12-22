# Mapas mentais

O módulo representa processos, diagnósticos e relações entre conhecimentos da RapidWiki. Um mapa pertence a um ou mais departamentos. A API permite gerir mapas e revisões compartilhadas, filtrar e paginar listagens e consultar o conteúdo publicado. A SPA oferece catálogo por departamento, criação de rascunhos, editor visual e visualização somente leitura.

## Domínio e persistência

- `MapaMental` tem identidade, autor, criação e dados oficiais. `PublicadoEm` registra a última publicação e `VersaoPublicada` começa em zero. O status é derivado desse contador. A versão publicada tem título, descrição, documento e vínculos próprios.
- `MapaMentalRascunho` tem chave primária `MapaMentalId`, identificador de revisão único, último editor, datas, metadados, documento e vínculos próprios. Há no máximo um rascunho por mapa, compartilhado pelos editores autorizados.
- `MapaMentalDepartamentos` e `MapaMentalRascunhoDepartamentos` são tabelas de junção com chaves compostas e índices de departamento. Os relacionamentos com autor, editor e departamentos restringem exclusões dos registros referenciados. A remoção do mapa remove seu rascunho e os respectivos vínculos. A exclusão de departamento vinculado retorna HTTP `409`. Remaneje os vínculos da versão publicada e do rascunho, quando presente.
- A API faz binding HTTP e traduz erros do módulo. MediatR executa os casos de uso e aplica as regras de negócio. O repositório usa o contexto EF Core existente e persiste documentos JSON em colunas `longtext`. Índices por data/ID sustentam a ordenação estável das listas. Os links a procedimentos ficam no documento, com validação e projeção por usuário.

A migration `AddMapasMentais` acrescenta somente as tabelas do módulo e atualiza o snapshot. Se outra branch alterar o modelo em paralelo, confira a ordem das migrations e reconcilie o snapshot na integração. Preserve as migrations já aplicadas.

## Documento JSON v2 e compatibilidade

A v2 mantém `nos` e `conexoes`. Ela aceita `noCentralId: null` quando não há árvore hierárquica, inclusive em canvas vazio. Elementos `forma`, `texto` e `nota` usam o modelo geométrico comum sem pertencer à árvore. A árvore tradicional, quando presente, ainda tem um central e cada secundário ligado por uma ramificação única. O visualizador lê v1 e v2. As ferramentas novas promovem apenas o rascunho a v2, preservando IDs, posições, métricas, vínculos e os registros oficiais.

As formas são retângulo, retângulo arredondado, quadrado, círculo, elipse, losango, triângulo, hexágono, paralelogramo, cilindro, documento e terminador. `aparencia` guarda `espessuraBorda`, `linhaBorda`, `opacidade`, `fonte`, `alinhamento`, `negrito`, `italico` e `sublinhado`. `ordem` define a pilha visual. Campos de estilo são valores restritos; funciona com o mesmo modelo dentro e fora do DOM.

Cada extremidade tem um ID de elemento e lado, ou uma coordenada livre em `origemLivre`/`destinoLivre`. As linhas têm `trajeto` reto, curvo, ortogonal ou suave, `setaInicial` e `setaFinal`, além de estilo, cor, espessura, opacidade e rótulo. O campo opcional `pontoTrajeto` guarda uma coordenada {x, y} do canvas para ajustar curvas, trajetos suaves e linhas ortogonais. O servidor aceita o campo na v2, dentro dos mesmos limites das extremidades livres. Documentos v2 sem o campo mantêm o trajeto automático. A v1 continua legível. Pontos livres viram âncoras virtuais no adaptador React Flow. Ao selecionar o trajeto reto, o ponto anterior fica disponível para quando o usuário voltar a um trajeto ajustável.

Escolha uma ferramenta e clique para inserir no tamanho padrão, ou arraste para definir as dimensões. O editor retorna à seleção e abre o texto no elemento recém-criado. Shift permite selecionar vários elementos. Arrastar sobre o fundo no modo de seleção cria uma caixa que inclui os elementos que a tocam. Espaço ativa a movimentação temporária do canvas. A roda e o gesto de pinça controlam o zoom. Os controles permitem enquadrar o mapa ou os nós selecionados. Alt desativa temporariamente o encaixe das guias durante a movimentação. Pressione Shift antes de redimensionar para manter a proporção.

Delete/Backspace exclui, Ctrl/Command+D duplica e Ctrl/Command+C/V copia e cola dentro da sessão do canvas. Esc cancela a inserção, a reconexão ou a edição textual em andamento. A cópia gera IDs únicos, mantém as conexões internas e usa extremidades livres nas pontas ligadas a elementos que ficaram fora da cópia. Nós copiados da árvore passam a formas independentes. A ordem visual é persistida. O ELK organiza o componente hierárquico.

## Documento JSON versão 1

```json
{
  "schemaVersion": 1,
  "noCentralId": "11111111-1111-4111-8111-111111111111",
  "nos": [
    {
      "id": "11111111-1111-4111-8111-111111111111",
      "tipo": "central",
      "texto": "Diagnóstico",
      "x": 0,
      "y": 0,
      "largura": 180,
      "altura": 64
    },
    {
      "id": "22222222-2222-4222-8222-222222222222",
      "tipo": "secundario",
      "texto": "Verificar atendimento",
      "x": 240,
      "y": 0,
      "largura": 180,
      "altura": 64
    }
  ],
  "conexoes": [
    {
      "id": "33333333-3333-4333-8333-333333333333",
      "origemId": "11111111-1111-4111-8111-111111111111",
      "destinoId": "22222222-2222-4222-8222-222222222222",
      "tipo": "ramificacao"
    }
  ],
  "visual": { "direcao": "direita" }
}
```

- Cada nó tem GUID, tipo, texto, posição e dimensões. `descricao`, `corFundo`, `corTexto`, `corBorda`, `estilo` e `procedimentoId` são opcionais. Estilos aceitos são `retangular`, `arredondado` e `elipse`. Cores usam `#RRGGBB`. Posições vão de −100.000 a 100.000 e dimensões de 16 a 4.096. Texto limita-se a 200 caracteres e descrição a 2.000.
- Conexões exigem GUID e dois nós distintos existentes. Podem incluir `pontoOrigem` e `pontoDestino` (`topo`, `direita`, `base`, `esquerda`), `linha` (`continua`, `tracejada`, `pontilhada`), `cor`, `espessura` de 1 a 12, `rotulo` de até 120 caracteres e `marcador` (`nenhum`, `seta`, `setaDupla`). `visual.direcao` aceita `direita`, `esquerda`, `abaixo` e `acima`.
- As conexões `ramificacao` formam uma árvore dirigida saindo do nó central. Cada nó secundário tem um pai, todos alcançam o central e ciclos são rejeitados. Conexões `personalizada` representam relações adicionais e ficam fora da hierarquia usada no layout automático.
- Ao excluir um nó, remova todas as suas conexões incidentes. Exclua a subárvore ou religue os filhos na mesma gravação. A exclusão da árvore inteira deve limpar `noCentralId` e usar o schema v2. Para substituir o nó central, envie simultaneamente um novo central e uma hierarquia válida.
- Um documento tem até 256 KiB em UTF-8, 300 nós e 900 conexões. IDs repetidos dentro de cada coleção, propriedades desconhecidas ou repetidas, esquema incompatível e referências estruturais inválidas são rejeitados. Cursores, seleção temporária, arraste e viewport ficam no cliente. O formato pertence ao módulo, com adaptadores para React Flow, ELK e exportação.

## Contratos REST

Prefixo `/app/v1/mapamental`. Os campos abaixo usam camelCase. As rotas protegidas usam o cookie do Identity.

| Método e rota | Acesso | Entrada | Sucesso |
| --- | --- | --- | --- |
| `GET /` | Sessão | Query `page`, `search`, `departamentoId`, `rascunhos` | `200`, página |
| `GET /{id}` | Sessão | GUID | `200`, versão publicada |
| `GET /{id}/edicao` | Admin, Editor | GUID | `200`, estado para edição |
| `POST /` | Admin, Editor | Dados do mapa | `201`, estado para edição e `Location` |
| `POST /{id}/revisao` | Admin, Editor | Query `versao` | `200`, estado para edição |
| `PUT /{id}/revisao` | Admin, Editor | `{revisaoId, versao, dados}` | `200`, estado para edição |
| `POST /{id}/publicacao` | Admin, Editor | `{revisaoId, versao}` | `200`, estado para edição |
| `DELETE /{id}/revisao/{revisaoId}` | Admin, Editor | Query `versao` | `204` |
| `DELETE /{id}` | Admin, Editor | Query `versao` | `204` |

- Dados do mapa são `{titulo, descricao, departamentosIds, conteudo}`. O documento é um objeto JSON. O título tem até 200 caracteres, a descrição opcional até 2.000 e há de 1 a 32 departamentos distintos.
- As listas retornam `{items, page, pageSize, totalItems}` com oito itens por página, ordenados por atualização decrescente e ID. A busca usa título e descrição. Cada item tem `id`, `titulo`, `descricao`, `autor` (`id` e `nome`), `criadoEm`, `atualizadoEm` e `versaoPublicada`. A consulta publicada retorna `{mapa, departamentosIds, conteudo}`.
- O estado para edição tem `id`, `versao`, `versaoPublicada`, `publicado` e `rascunho`. Cada uma das duas versões pode ser nula. O rascunho tem `revisaoId`, `titulo`, `descricao`, `editorId`, `criadoEm`, `atualizadoEm`, `departamentosIds` e `conteudo`. O valor padrão `rascunhos=false` lista publicados. `rascunhos=true` lista rascunhos iniciais e revisões acessíveis.
- `400` indica requisição inválida, `401` sessão ausente, `403` papel ou escopo insuficiente, `404` recurso indisponível para aquele usuário, `409` revisão/versão obsoleta ou transição incompatível e `413` requisição que excede o limite HTTP. Erros de domínio do módulo usam Problem Details.

## Autorização e revisão

Admin tem acesso global. Para outros usuários, a leitura combina a permissão efetiva, o nível mínimo de visibilidade e ao menos um departamento em comum. A edição respeita também o nível registrado do autor. Em mapa publicado com revisão, basta um vínculo com a publicação e um com a revisão. Alterar os vínculos exige acesso aos departamentos adicionados ou removidos. As mesmas regras valem para acesso por ID, exportações e salas de colaboração. [Acesso a conteúdos](authentication.md#acesso-a-conteúdos)

Um vínculo novo exige permissão de consulta e um procedimento publicado e acessível para quem grava. IDs restritos, removidos ou fora de publicação são ocultados na leitura, na exportação e nos eventos da sala. O servidor preserva o vínculo quando um editor salva um nó que recebeu com a referência oculta. O texto do nó continua sendo definido por quem edita o mapa.

Criar inicia um rascunho. A primeira publicação promove conteúdo, metadados e departamentos oficiais. Editar um publicado começa com `POST /revisao`, que copia a versão oficial. O salvamento só muda a revisão. Publicar promove a revisão e a encerra na mesma transação. Descartar remove a revisão de um publicado e mantém a versão oficial. Para remover um mapa que ainda seja rascunho inicial, use a exclusão do mapa.

## Concorrência atual

`versao` é o contador do agregado e é independente de `versaoPublicada`. Mutações exigem a versão observada, e as mutações de um rascunho exigem também o GUID da revisão ativa. O EF Core verifica a versão original no MySQL na gravação. Cada transição avança a versão do agregado, inclusive início e descarte, para impedir a reutilização de uma versão antiga após recriar uma revisão. Disputas na gravação retornam `409` e o cliente deve buscar o snapshot, apresentar o conflito e reaplicar a intenção. O editor atual salva manualmente. Em caso de conflito mantém a edição local, bloqueia novas gravações com o token obsoleto e pede confirmação para recarregar quando há mudanças pendentes.

## Colaboração em tempo real

O Hub autenticado usa `/app/v1/hubs/mind-maps`, com cookies, origens permitidas da SPA e fechamento no vencimento da autenticação. A sala identifica um mapa e o GUID da revisão ativa. Read-only consulta a versão publicada por REST.

| Método | Contrato |
| --- | --- |
| `Join(mapaId, revisaoId)` | Revalida usuário, papel e departamentos e retorna snapshot autorizado com a versão do agregado. |
| `Snapshot()` | Recupera o snapshot autorizado da sala atual para reconciliação. |
| `Apply(operacao)` | Recebe ID, versão esperada, tipo (`editar`, `desfazer`, `refazer`) e lote atômico de alterações. Confirma após persistência. Repetição confirmada retorna nulo e o cliente consulta o snapshot. |
| `Pulse(presenca)` | Atualiza cursor, seleção, prévias e estado pendente. Retorna participantes, versão, a lista de nós com vínculos visíveis e `salaPendente`, calculado com a mesma verificação das operações REST e excluindo a conexão solicitante. |
| `Lease(id)` / `Release(id)` | Reserva temporariamente o elemento em edição textual e libera a reserva ao concluir. |
| `Applied` | Evento por destinatário com versão anterior, versão confirmada, ID da operação e projeções de entidades alteradas. |
| `Closed` | Revisão encerrada ou acesso revogado. O cliente interrompe o envio e preserva a cópia local quando há pendências. |

Cada alteração contém coleção (`nos`, `conexoes`, `documento` ou `dados`), ID, valores esperados e novos valores. Uma edição envia apenas os campos alterados. Inserções e remoções enviam a entidade. Coleções do documento e dos metadados usam GUID vazio. O servidor resolve a identidade pela sessão, revalida acesso, aplica as precondições ao estado atual e valida o documento resultante. A versão esperada pode estar atrás somente se todas as precondições continuarem válidas. Mudanças incompatíveis retornam conflito. O cliente entrega as alterações próprias em lotes, inclusive movimentação múltipla e layout, e não repete substituições do documento.

O repositório persiste rascunho, incremento de versão e recibo da operação em uma transação. O recibo guarda mapa, revisão, ID, autor, versão, data e hash do pedido. Um envio idêntico pode ser confirmado após perda de conexão ou reinício da API. Um ID reutilizado com outro autor ou payload falha. A retenção acompanha o ciclo de vida do mapa, com exclusão em cascata. Uma barreira em memória ordena mudanças por mapa em uma única instância; o token EF protege a escrita no banco. REST rejeita sobrescrita integral enquanto a sala está ativa.

O frontend segue as versões confirmadas e reaplica mudanças locais cujas precondições ainda valem. Na reconexão, reingressa pela revisão e tenta o mesmo ID se o envio anterior ficou sem confirmação. Um salto na sequência, permissão de vínculo alterada ou confirmação duplicada recupera o snapshot autorizado. Conflitos mantêm o conteúdo local, suspendem novos envios e permitem recarregar o estado do servidor após confirmação. O undo/redo opera somente na pilha local e verifica os campos afetados antes de enviar a inversa; mudanças remotas disjuntas são preservadas.

Durante a movimentação, o redimensionamento e o ajuste de linhas, o editor renderiza uma prévia local. Ao terminar o gesto, aplica somente os campos alterados ao documento atual e envia uma operação para o autosave. Pulsos efêmeros transmitem as prévias de geometria, presença e cursores. Alterações remotas em outros elementos continuam visíveis durante o gesto. Uma alteração remota nos mesmos campos de geometria invalida a confirmação do gesto. O protocolo de operações e a persistência existentes também transportam `pontoTrajeto`. Cursores, seleção, prévias e reservas ficam em memória. Há até 12 conexões por revisão, quatro por usuário e 256 membros ativos por instância. A presença expira em 15 segundos e as reservas em oito segundos, renovadas durante a edição textual. O backend bloqueia mutações de elementos reservados por outra conexão e alterações de extremidades que citam nós reservados. O modo desconectado mantém alterações pendentes em memória e suspende novas edições até recuperar a sessão.

Salvar manualmente drena a operação pendente. O editor habilita a publicação e sua confirmação quando o trabalho local está confirmado, a projeção está atualizada e o último pulso da sessão indica que a sala está estável. A interface sinaliza operações colaborativas pendentes e a espera pela estabilidade da sala, inclusive quando há reservas ativas.

Publicar, descartar e excluir exigem versão atual e verificam a sala novamente no servidor. Se houver trabalho pendente de outra sessão, a API retorna `409` com o tipo `urn:rapidwiki:mind-map-room-pending`. O editor aguarda um pulso novo antes de habilitar outra tentativa de publicação. Conflitos de versão seguem o fluxo de recarregamento. A confirmação bem-sucedida encerra a sala e remove reservas. Envios tardios encontram a revisão encerrada, e o cliente mantém as mudanças não confirmadas. A última versão publicada permanece disponível enquanto uma revisão está aberta.

O Hub verifica a conta ativa, o papel atual e o escopo de departamentos em cada consulta ou mutação. Antes de distribuir uma projeção persistida, repete a verificação por destinatário. A autorização de procedimento é aplicada ao snapshot e à projeção. A presença é entregue somente em resposta a pulsos autorizados. O cliente atualiza a projeção quando a lista de vínculos visíveis muda. A configuração de Apache e as limitações operacionais estão descritas em [Publicação](deployment.md#signalr-para-mapas-mentais).

## Catálogo, editor e leitura

| Rota da SPA | Tela |
| --- | --- |
| `/departments/:departmentId/mind-maps` | Catálogo do departamento, com pesquisa, paginação e filtro de rascunhos para editores |
| `/drafts/mind-maps` | Rascunhos e revisões acessíveis |
| `/mind-maps/new` | Criação com título, descrição e departamentos |
| `/mind-maps/:mindMapId` | Versão publicada com canvas somente leitura |
| `/mind-maps/:mindMapId/edit` | Edição, revisão, publicação, descarte e exclusão |

O catálogo também é acessível pelos cards e pelas abas do departamento, pelos atalhos de favoritos e pelo menu **Criar**, que abre o formulário de mapa mental. O formulário seleciona o departamento de origem, quando permitido, aceita o nível mínimo de visibilidade, cria o nó central e abre o rascunho. Mapas publicados exigem o início explícito de uma revisão. Publicar salva primeiro as mudanças pendentes, se houver, e em seguida usa a versão retornada pela API. A navegação interna e o fechamento ou recarregamento da aba protegem mudanças locais.

No editor, **Detalhes do mapa** agrupa título, descrição e departamentos. Título e descrição entram no autosave quando o campo perde foco, após remover espaços nas extremidades. A barra de ferramentas fica acima do canvas e quebra em linhas conforme a largura disponível. Zoom, enquadramento e panorama continuam no canvas.

As telas estão em `src/pages/MindMaps/`, a persistência HTTP em `src/services/mindMapService.ts` e o fluxo de gravação em `src/hooks/useMindMapEditor.ts`. `src/components/MindMap/` contém canvas, nós, conexões, painel contextual e adaptador React Flow. O documento canônico usa schema v1 ou v2. O adaptador projeta o documento em elementos do React Flow e aplica somente posição e dimensões intencionais ao estado persistido. Seleção, panorama, zoom, arraste e medidas internas ficam fora do documento. Operações de adicionar, conectar, editar e remover atuam sobre os elementos afetados. O servidor preserva referências restritas de nós existentes quando a projeção do cliente omite o vínculo.

O editor aceita arraste, redimensionamento, texto, descrição, cores, forma e ramificação. Passe sobre um elemento para ver os pontos de conexão. Arraste a partir de um ponto e solte sobre outro elemento ou sobre um de seus pontos. Selecione uma linha para arrastar sua origem, destino ou ponto de trajeto. A linha acompanha o ponteiro durante o gesto. Conexões personalizadas aceitam pontas livres ao soltar no fundo. Ramificações mantêm o mesmo nó filho e aceitam apenas pais que preservem a árvore. O duplo clique abre texto no próprio elemento. Ctrl/Command+Enter ou saída do campo confirma a edição em uma operação. Escape restaura o texto anterior. Os atalhos de texto seguem o comportamento do navegador. Excluir uma ramificação ou um nó hierárquico exige confirmação e remove a subárvore e suas conexões incidentes. A exclusão do nó central remove toda a árvore e mantém os elementos livres restantes, sem deixar conexões ligadas aos nós excluídos. É possível esvaziar o mapa e inserir um novo nó central. O modo somente leitura permite selecionar um nó para consultar seu texto ou seguir um vínculo visível, além de zoom, panorama e enquadramento. O link de edição depende da autorização confirmada pela API.

A SPA carrega React Flow apenas nas rotas de edição e leitura. A dependência `@xyflow/react` está fixada em `13.0.3`, versão estável sob licença MIT compatível com React e React DOM 19. A estilização usa CSS Modules e tokens de tema da RapidWiki.

## Histórico do editor

O histórico do rascunho retém até 50 operações. Cada operação guarda as entidades afetadas, os valores anteriores e posteriores e a posição original das inserções e remoções na coleção. Ao reproduzir uma atualização, aplica somente os campos que mudaram. A remoção de um ramo e suas conexões é uma operação atômica. Arraste e redimensionamento se agrupam por gesto, texto por sessão de foco e cores por interação. Seleção, zoom e panorama ficam fora do histórico.

Desfazer usa Ctrl/Command+Z. Refazer usa Ctrl/Command+Shift+Z ou Ctrl+Y. Dentro de campos de texto, o navegador controla esses atalhos. Uma nova alteração descarta as operações de refazer. A confirmação de um salvamento atualiza a base usada pelo indicador de alterações pendentes. O histórico pode continuar após um salvamento quando o servidor devolve o mesmo documento visível. Uma troca de revisão, recarga explícita ou mudança na projeção do servidor reinicia o histórico. O histórico local não reconstitui vínculos ocultos pelo servidor.

As operações inversas validam os campos da versão atual antes de persistir. Isso permite desfazer alterações próprias depois que outro colaborador altera um campo diferente ou outro elemento.

## Organização automática

O menu **Organizar mapa** executa ELK.js `0.12.2` sob demanda em Web Worker. A biblioteca usa a licença dupla EPL-2.0 ou GPL-3.0-or-later. O layout em camadas usa dimensões persistidas e somente ramificações. O modo horizontal distribui a árvore para a direita. O vertical distribui para baixo. O bilateral reparte subárvores inteiras entre os dois lados por uma estimativa de altura e compõe os dois resultados sobre o mesmo nó central. Conexões personalizadas, tamanhos, estilos e vínculos permanecem no documento. Cada execução registra uma única operação e reenquadra o mapa.

## Procedimentos vinculados

Selecione um nó e use **Vincular procedimento** para pesquisar o catálogo publicado e paginado. O filtro lista departamentos acessíveis. O catálogo usa a busca existente por título e descrição. O editor e a leitura consultam o título atual pelo endpoint autorizado do procedimento. O link abre em outra aba. Na edição, um procedimento acessível pode ser substituído ou desvinculado, mantendo o texto do nó. O JSON guarda somente `procedimentoId`.

A API continua validando existência, publicação e acesso. Referências restritas são ocultadas na projeção e preservadas no servidor ao salvar um nó existente sem o vínculo visível. Se um procedimento deixar de estar disponível, o painel mostra um aviso genérico e suspende a abertura. A busca e a visualização do título reutilizam os contratos existentes.

## Exportação PNG e PDF

O cabeçalho da edição e da leitura oferece **Exportar**. O arquivo usa o título normalizado do mapa. O conteúdo gráfico vem de um SVG gerado no servidor a partir do documento autorizado, com a mesma tabela de contornos e pontos de conexão do editor. O renderizador ordena as camadas, calcula limites incluindo curvas, rótulos e setas e acrescenta 28 unidades de margem. O resultado independe do viewport e exclui os controles e a presença do editor. A exportação aceita os schemas v1 e v2.

O navegador rasteriza o SVG em PNG com Canvas API. As opções são 1×, 2× (padrão) e 3×, com fundo branco (padrão), transparente ou do tema atual. O limite é de 8192 pixels por lado e 24 milhões de pixels por imagem. Quando a opção escolhida excede o limite, o menu informa a escala disponível e habilita **Ajustar aos limites**. As cores explícitas são preservadas e a paleta padrão acompanha o fundo.

O QuestPDF usa a mesma representação vetorial com fundo branco. A página tem título, descrição, autor, departamentos, data UTC e a identidade institucional dos PDFs de procedimentos. O padrão é A4 com orientação automática. Há A3, retrato, paisagem e página ajustada ao conteúdo. A página ajustada acompanha as dimensões do gráfico, até 12.000 pt por lado. Metadados extensos podem ocupar páginas anteriores à página gráfica. Se o texto estimado ficar abaixo de 5 pt, a API pede um papel maior, página ajustada ou PNG, conforme a opção em uso. A quebra de linhas no SVG pode variar em relação ao navegador conforme as fontes disponíveis.

### Contratos

| Rota | Opções |
| --- | --- |
| `GET /app/v1/mapamental/{id}/pdf` | `papel=a4\|a3\|ajustado`, `orientacao=auto\|retrato\|paisagem` |
| `GET /app/v1/mapamental/{id}/svg` | `fundo=branco\|transparente\|claro\|escuro` |

As duas rotas retornam anexos com `Content-Disposition` e a mídia correspondente. Sem `revisaoId`, servem a versão publicada acessível ao usuário. O parâmetro opcional `versao` nesse contexto verifica a versão publicada. Para rascunhos, envie `revisaoId` e `versao` do agregado, com autorização de edição sobre o mapa e a revisão. A API retorna 409 se a versão esperada tiver mudado. O escopo de leitura já existente também filtra indicadores de procedimentos vinculados.

Na edição, a interface aguarda a confirmação do trabalho local pelo SignalR antes de solicitar o arquivo. A API consulta um snapshot da persistência e rejeita versões divergentes. A exportação apenas lê o snapshot e usa os serviços de geração em memória. A edição e a presença dos colaboradores podem continuar. O cliente envia somente opções e identificadores de versão.

O PNG usa APIs nativas do navegador. O PDF reaproveita o QuestPDF e a [licença configurada no ambiente](deployment.md#licença-em-produção).
