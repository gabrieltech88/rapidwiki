# Frontend

A SPA usa React 19, TypeScript 6, Vite 8, React Router 7, Axios e Tiptap 3. O [package.json](../RapidWiki.Frontend/package.json) declara os intervalos de dependências. O [package-lock.json](../RapidWiki.Frontend/package-lock.json) resolve React 19.2.8, TypeScript 6.0.3, Vite 8.2.2, React Router 7.18.3, Axios 1.20.0 e Tiptap React 3.31.3.

## Design System

Use `Select` para uma escolha, `MultiSelect` para várias e `Combobox` para pesquisar opções. Importe os três de `@/design-system/Selectors` e associe o controle ao rótulo, à dica e ao erro por meio de `Field`. Os seletores usam Base UI para a navegação por teclado, o foco e os estados de seleção. Use `SearchInput` em buscas e `SectionNav` para links entre seções da mesma área. [Guia do Design System](design-system.md)

## Navegação global

A barra lateral agrupa módulos, favoritos e administração. O menu **Criar** reúne as ações autorizadas e mantém o departamento sugerido ao abrir formulários de procedimentos, mapas ou arquivos. No celular, o menu lateral abre como diálogo, aceita Esc e devolve o foco ao botão ao fechar. Ao entrar em outra página, o foco passa para o conteúdo principal. Alterações de filtro na mesma rota preservam o foco.

O cabeçalho reúne breadcrumbs, notificações e menu da conta. Os breadcrumbs exibem a hierarquia da rota e usam o nome do departamento quando ele já está disponível nos favoritos. Os níveis anteriores são links quando o perfil tem acesso ao destino. A rota legada de procedimentos do departamento mantém o mesmo contexto que a rota atual. O menu da conta alterna o tema usando a preferência já persistida. O primeiro atalho de teclado leva diretamente ao conteúdo principal.

A busca de procedimentos, os catálogos de mapas, a lista de arquivos e os rascunhos registram seus filtros e páginas na URL. Os atalhos de retorno dos procedimentos usam a lista de origem quando a navegação começa por ela. Em arquivos, **Adicionar arquivo** sugere o departamento da lista e **Voltar aos arquivos** recupera a consulta.

## Organização e estado

| Caminho em `RapidWiki.Frontend/` | Responsabilidade |
| --- | --- |
| `src/main.tsx`, `src/App.tsx` | Montagem da SPA, providers de autenticação e tema e integração do roteador |
| `src/routes/` | Árvore de rotas, layout e guarda de sessão |
| `src/pages/` | Telas, estado de carregamento e erro, filtros, paginação e formulários |
| `src/components/` | Layout, navegação, componentes compartilhados e extensões e controles do Tiptap |
| `src/hooks/`, `src/contexts/` | Hooks reutilizáveis, sessão, tema e favoritos |
| `src/api/`, `src/services/`, `src/types/` | Cliente Axios, operações por domínio e tipos usados nas telas |
| `src/lib/` | Utilitários do editor, processamento de conteúdo e upload de imagens |
| `src/styles/`, `public/`, `tests/` | Estilos e variáveis globais, recursos públicos e regressões de conteúdo |

Sessão e tema usam React Context. Estado de tela e formulário usa hooks locais. O tema é salvo em `localStorage` e aplicado pelo `ThemeProvider.tsx`. A sessão usa cookie e é reconstituída chamando `GET /auth/me` pela base da API. Veja [Autenticação](authentication.md).

## Rotas

| Caminho | Tela |
| --- | --- |
| `/login`, `/change-password` | Entrada e troca de senha |
| `/` | Início |
| `/departments` | Catálogo de departamentos acessíveis, com pesquisa por nome e filtros Todos e Favoritos |
| `/departments/:departmentId`, `/departments/:departmentId/procedures` | Procedimentos do departamento |
| `/procedures/:procedureId`, `/procedures/:procedureId/edit`, `/procedures/new` | Leitura, edição e criação |
| `/drafts`, `/procedures/drafts` | Rascunhos de procedimentos |
| `/drafts/mind-maps` | Rascunhos e revisões de mapas mentais |
| `/departments/:departmentId/mind-maps` | Catálogo de mapas mentais do departamento |
| `/mind-maps/new`, `/mind-maps/:mindMapId`, `/mind-maps/:mindMapId/edit` | Criação, leitura e edição de mapas mentais |
| `/departments/:departmentId/arquivos`, `/arquivos/novo` | Lista de arquivos e envio |
| `/documentation-standard` | Página do padrão de documentação |
| `/admin` | Administração de usuários e departamentos |
| `/gmuds` | Lista de GMUDs com busca e filtros por status, tipo, setor e período |
| `/gmuds/nova`, `/gmuds/nova?origem=:id` | Nova GMUD e GMUD de correção (`Editor` e `Admin`) |
| `/gmuds/:gmudId`, `/gmuds/:gmudId/editar` | Detalhe com aprovação, execução, conclusão, ocorrências e histórico; edição |

`ProtectedRoute` envolve o layout principal e decide entre tela de carregamento, login, troca de senha ou rota interna. A sidebar e telas de escrita usam o perfil para apresentar ações. As permissões efetivas vêm da API.

Endereços sem rota exibem a página **Página não encontrada**, com um link para voltar ao início.

## Navegação e favoritos

A Sidebar reúne Acesso rápido, GMUD, Favoritos, Gerenciamento para administradores e o menu de conta com tema e logout. A seção GMUD mostra **Nova GMUD** para `Editor` e `Admin` e **GMUDs** para todos. No desktop, a Sidebar pode ser recolhida para uma barra de ícones. Em telas menores, abre como um painel modal. Os favoritos podem ser recolhidos e têm rolagem própria. Os cards de departamentos e os favoritos oferecem atalhos para Procedimentos, Mapas mentais e Arquivos. O menu **Criar** reutiliza os formulários existentes para procedimentos, mapas mentais e envio de arquivos, conforme o perfil. Em uma rota de departamento, o formulário usa esse departamento como seleção inicial após confirmar que ele é elegível.

No mobile, o menu **Criar** abre dentro do diálogo da Sidebar para receber toque e foco enquanto o painel está aberto. Na Base de Conhecimento, a paginação aparece abaixo da listagem quando há mais de uma página. A navegação entre páginas leva o foco e a rolagem de volta ao cabeçalho da listagem.

Em Favoritos, o título e os departamentos usam cores neutras. Os chevrons indicam a expansão e a cor de destaque identifica o atalho da página ativa.

O catálogo usa a listagem de departamentos acessíveis da API. A busca ignora acentos e pode ser combinada com o filtro de favoritos. Procedimentos, Mapas mentais e Arquivos compartilham o cabeçalho do departamento. Os rascunhos e o mural reutilizam a mesma navegação entre seções. `DepartmentFavoritesProvider` é montado no layout protegido com a chave da conta autenticada e consulta os favoritos da sessão. Após a confirmação da API, atualiza a estrela no catálogo e os atalhos da Sidebar usando o mesmo estado. Logout e troca de conta descartam esse estado. A preferência fica no MySQL e é recuperada ao iniciar outra sessão.

O catálogo usa `useToast` para informar o sucesso ou a falha ao favoritar ou desfavoritar. O `ToastProvider` do layout protegido suporta sucesso, erro, informação e aviso. As notificações aparecem no canto inferior direito e fecham em cerca de quatro segundos ou pelo botão de fechar.

## Integração HTTP

[api.ts](../RapidWiki.Frontend/src/api/api.ts) cria uma instância Axios com `VITE_API_URL` e `withCredentials: true`. Os serviços conhecem os nomes dos campos da API e os adaptam para os modelos da interface, como `titulo` para `title` e `deveAlterarSenha` para `mustChangePassword`. Listagens paginadas interpretam `items`, `page`, `pageSize` e `totalItems`. Formulários de arquivos enviam `FormData` e downloads usam resposta binária. Confira as [rotas e contratos](api.md) ao alterar serviços.

## Administração

A criação de usuários envia o telefone vazio e a edição reenvia o valor retornado pela API para preservar os cadastros existentes. As áreas de usuários, departamentos, cargos e catálogos têm navegação comum. As buscas de usuários e departamentos são independentes. Os filtros e a página ficam na URL, e o retorno da saúde e dos catálogos de GMUD recupera a tela de origem.

## Categorias de avisos

Em **Gerenciamento > Administração > Categorias de avisos**, a seção **Categorias de avisos** aparece para sessões com a permissão administrativa correspondente. A lista inclui categorias ativas e inativas. O administrador pode criar, renomear, desativar e reativar categorias. A exclusão pede confirmação e, se o banco bloquear a operação por uma referência, a interface orienta a desativação. [Contrato da API](api.md#categorias-de-avisos)

## Saúde da API

Em **Administração > Saúde da API**, a role `Admin` pode alternar entre 1h e 24h, consultar CPU, RAM, uptime e MySQL e ordenar os endpoints por volume, p95, 4xx ou 5xx. Os gráficos mostram requisições, erros, CPU média, RAM média e latência média e p95. Os três gráficos novos usam blocos de cinco minutos nas duas janelas. Lacunas indicam períodos sem amostra. O painel destaca p95 a partir de 1 s e sinaliza indisponibilidade da API após erro de comunicação, identificando a última amostra disponível. Período, busca por método ou rota e ordenação são preservados na URL. O polling a cada 30 segundos é cancelado ao sair da tela ou trocar de janela e não prolonga a sessão por renovação deslizante. A [API](api.md#saúde-da-api) valida a autorização e mantém os agregados em memória até o próximo restart.

Se o MySQL estiver indisponível quando o login ou a revalidação da sessão precisar consultar o banco, a autenticação pode falhar mesmo com o processo da API em execução. Nessa situação o painel protegido pode ficar inacessível e a última sondagem pode não aparecer na tela. Consulte os logs da API no journal do systemd para distinguir falha de autenticação de indisponibilidade do processo.

## GMUD

As telas ficam em `src/pages/Gmud/`: `GmudList`, `GmudForm` e `GmudDetail`, com estilos compartilhados em `Gmud.module.css` e peças comuns (selos de status e lista de regras) em `GmudParts.tsx`. O serviço é [`gmudService.ts`](../RapidWiki.Frontend/src/services/gmudService.ts), os tipos estão em `src/types/Gmud.ts` e os rótulos e conversões de data em `src/lib/gmud.ts`. Os tipos mantêm os nomes de campo da API, porque o módulo inteiro usa o vocabulário do processo. O fluxo e as regras estão no [guia de GMUD](gmud.md).

Ao abrir o link de validação sem sessão, o login retoma o detalhe da GMUD. O destino vem do estado da navegação e só aceita uma rota completa no formato `/gmuds/<UUID>`.

- **Lista:** os filtros ficam na URL (`search`, `status`, `tipo`, `ambiente`, `de`, `ate` e `page`), e a busca é aplicada após uma pausa na digitação. O período usa o dia local inteiro. O filtro de ambiente usa a lista de `get_ambientes`, e cada item mostra os ambientes afetados.
- **Formulário:** organizado nos blocos do processo, com listas de passos e comunicações que permitem incluir, remover e reordenar itens. Prioridade fica ao lado do tipo; protocolos IXC e links de documentação são incluídos um a um (Enter ou **Adicionar**) e aparecem como etiquetas removíveis, e a documentação aceita só endereços `http` ou `https`; os ambientes afetados são caixas de seleção carregadas de `get_ambientes`. No impacto, a duração da indisponibilidade é escolhida em horas, em blocos de 30 minutos, e **Pode impactar clientes** abre a quantidade e a observação. No bloco **Equipe responsável**, executores e validadores são escolhidos numa lista e viram etiquetas removíveis; a lista de validadores mostra só `Admin` e `Editor` (`gestor` em `get_usuarios`) e deixa de fora o solicitante, o responsável técnico e os executores. O mesmo bloco tem o campo de recursos necessários para implementação. O risco tem nível, risco da execução e risco da não implementação. A janela tem a data alternativa (backup) e o backup de dados. A descrição de cada passo é uma caixa de texto que cresce com o conteúdo. Na comunicação, **Avisar usuário da wiki** pesquisa usuários ativos por nome ou e-mail e inclui o escolhido com o canal E-mail e o e-mail do cadastro; trocar o canal para Telefone ou WhatsApp preenche o telefone, e o contato continua editável. A parte de um usuário da wiki fica somente leitura, e um usuário que deixou de estar ativo vira parte digitada ao abrir o formulário. Salvar não envia a GMUD; o envio fica no detalhe, que mostra as pendências. As datas usam `datetime-local` no fuso do navegador e são enviadas em ISO UTC. Ao editar uma GMUD aprovada, a tela avisa que ela volta para a validação. A GMUD de correção copia da original prioridade, protocolos, ambientes, impacto, equipe responsável e comunicação, mas não a documentação. O detalhe e o PDF mostram os links de documentação, e o detalhe os abre em nova aba. Alterações não salvas são protegidas como no formulário de procedimentos.
- **Detalhe:** os botões dependem de `acoes`, calculado pela API para o usuário da sessão. O painel de regras mostra, conforme o status, as pendências de envio, a validação (V01), as condições para encerrar a execução ou as de conclusão (C01, C02). Uma transição recusada com `422` lista as regras pendentes. O bloco **Validadores** destaca quem ainda não deu o De acordo ou não comentou a execução e tem a tabela com a coluna **Validação do plano** (só na GMUD normal) e a coluna **Comentário da execução**, depois do encerramento, com a data de cada registro. Os botões De acordo, Não de acordo, Execução sem ressalvas e Execução com ressalvas ficam na barra de ações, só para o validador. A descrição dos passos preserva as quebras de linha. Quem opera a execução altera o status dos passos e marca as comunicações enviadas na própria tabela. Encerrar a execução, aprovar como gerente (emergencial), cancelar, iniciar a execução, validar, comentar e registrar ocorrência abrem um diálogo que exige o texto quando a regra pede. A lista e o detalhe mostram selos de status, tipo, prioridade, risco e **Aguardando gerente** na emergencial pendente. O histórico aparece do mais recente para o mais antigo, com o papel de cada pessoa.
- **Datas da GMUD:** o seletor compartilhado usa calendário com horário de 24 horas e aceita digitação em dd/MM/aaaa HH:mm. Os campos mantêm o horário local durante a edição e usam a conversão existente para UTC ao enviar. Início, fim e deadline podem ficar vazios no rascunho e são exigidos no envio para validação.
- **Administração:** a comunicação da GMUD continua a usar o telefone dos cadastros que já têm esse dado. O modal de usuário permite configurar **Gerente da empresa**, e a lista indica a função ao lado do perfil.

O painel de andamento mostra a próxima etapa, o responsável técnico e os validadores pendentes. As regras avaliadas pela API ficam acessíveis pelo atalho **Ver impedimentos desta etapa**. Os atalhos de seção levam ao plano e ao histórico sem sair da tela. O retorno pela interface recupera os filtros e a página da lista de GMUDs.

## Editor, imagens e visualização

A criação e a edição de procedimentos compartilham as seções **Identificação**, **Acesso e publicação** e **Conteúdo**. Em telas largas, as duas primeiras ficam lado a lado e o editor ocupa toda a largura disponível. O atalho **Padrão de documentação** abre o guia em outra aba.

- O `SimpleEditor` usa Tiptap e extensões de formatação, listas, tabelas, links e imagens. A edição grava `JSON.stringify(editor.getJSON())` no campo de conteúdo e carrega JSON existente ou Markdown legado.
- A página `Procedure` renderiza o JSON com o schema do Tiptap em HTML estático. O navegador controla a seleção e a cópia nativas, inclusive dentro de tabelas e blocos de código. O fallback Markdown usa React Markdown e `remark-gfm`. Nos dois formatos, o botão **Copiar código** envia o texto integral do bloco para a área de transferência e informa o resultado pelo toast.
- No editor, selecione a imagem para exibir as oito alças. As alças centrais ajustam um único eixo. Os cantos preservam a proporção original, com ajuste livre ao segurar Shift. A largura fica limitada à área de edição. Ao soltar a alça, a edição grava `width` e `height` em pixels nos atributos existentes do nó `image`. O arquivo armazenado e o alinhamento permanecem intactos. Imagens antigas sem dimensões usam o tamanho natural limitado pela área disponível. A leitura e o QuestPDF reaproveitam as dimensões salvas dentro dos respectivos limites de layout.
- A seleção nativa usa o mesmo par de cores de alto contraste na edição e na leitura, nos dois temas. Ao abrir uma ferramenta, a extensão `Selection` do Tiptap mantém o trecho destacado até o foco voltar ao editor. A barra de formatação quebra em linhas conforme a largura disponível.
- O upload valida o arquivo, envia ao endpoint de imagem, recompõe a URL com a base da API e verifica o carregamento da imagem antes de inseri-la. Ao colar um arquivo de imagem ou HTML com imagens incorporadas, o editor usa o mesmo upload, com limite de 5 MB por imagem. Imagens copiadas de procedimentos são lidas com a sessão atual e reenviadas antes do salvamento. URLs públicas externas continuam como referências. Nós `imageUpload` representam uploads temporários. O formulário bloqueia o salvamento com upload pendente e a leitura remove placeholders legados.
- `ProcedureForm` usa `useBlocker` e `beforeunload` para proteger edições não salvas. Visualização e formulário usam endpoints diferentes para que uma revisão de publicado apareça na edição mantendo a versão publicada na tela de leitura dos usuários autorizados.
- Em procedimentos, o painel **Aprovação** apresenta o estado, a cobertura por departamento e o parecer. Depois de salvar, o Editor envia para aprovação. O Gestor pode aprovar explicitamente sua revisão pelos departamentos que representa ou encaminhá-la a um administrador. O Admin pode aprovar por todos os departamentos. A publicação manual usa a revisão aprovada e exige recarregar quando a versão muda em outra sessão. A publicação direta do Admin fica disponível na primeira publicação.
- A criação de procedimentos, mapas mentais e arquivos permite escolher o nível mínimo de visualização. A seção **Visibilidade** nos conteúdos existentes aplica a mudança imediatamente e usa o limite atualizado retornado pela API. [Regras de conteúdo](authentication.md#acesso-a-conteúdos)

## Exportação para PDF

Na página de leitura, **Exportar PDF** ocupa a mesma área das demais ações e também aparece para o perfil de leitura. O botão apresenta o estado de carregamento e fica indisponível enquanto existe um download em andamento. A troca de página cancela a requisição pendente.

O serviço usa o cliente Axios autenticado, recebe um Blob e inicia o download com o nome do cabeçalho `Content-Disposition`, incluindo nomes UTF-8. Falhas na exportação ou no download acionam o toast de erro do layout protegido.

## Mapas mentais

O canvas suporta documentos v1/v2, edição livre, seleção múltipla e presença do SignalR. Os nós definem pontos de conexão a partir do contorno da forma. O editor de conexões mantém a linha visível durante o ajuste de extremidades e trajetos. As prévias de gestos ficam em memória. O autosave transmite somente alterações confirmadas pelo gesto, por elemento. O texto em edição fica no próprio nó e a versão publicada continua disponível via REST. Veja [Mapas mentais](mind-maps.md).


As telas de administração, procedimentos, GMUDs, arquivos e catálogos são carregadas por rota sob demanda. O catálogo e a criação usam os padrões da SPA e o cliente Axios existente. O editor e a visualização carregam React Flow sob demanda. A edição usa a revisão compartilhada com proteção contra alterações pendentes, histórico local e organização pelo ELK.js em Web Worker. O catálogo de procedimentos para vinculação filtra publicados e respeita o escopo da API. Na edição e na leitura, o título autorizado abre em nova aba. Veja os [fluxos e adaptadores de mapas mentais](mind-maps.md#catálogo-editor-e-leitura).

O menu **Exportar** aparece na leitura e na edição. O frontend usa o cliente Axios autenticado para receber o PDF ou o SVG da versão esperada. O PNG é produzido em Canvas API com o tamanho de saída limitado antes da decodificação do SVG. O menu informa a escala compatível quando o tamanho solicitado excede o limite e impede downloads simultâneos. No editor, a exportação aguarda o envio pendente do SignalR.

## Central de notificações

O sino do layout autenticado mostra o contador e uma prévia de cinco entregas. **Ver histórico** abre `/notifications`, com páginas de 20 itens. Uma entrega pode ser marcada individualmente ou pela ação **Marcar todas como lidas**. Para abrir o recurso, a SPA solicita a rota autorizada no momento do clique e navega somente após o servidor concluir a leitura.

`NotificationsProvider` mantém a conexão SignalR e atualiza a consulta ao receber o evento, ao conectar ou reconectar, ao voltar ao aplicativo e a cada 30 segundos enquanto a aba está visível. Com o sino fechado, a API consulta somente o contador. A prévia é carregada ao abrir o sino. O estado vem da API. A leitura da central é independente da confirmação de ciência. [Contrato da API](api.md#central-de-notificações)

## Notificações

Use `useToast()` nas ações iniciadas pelo usuário. O `ToastProvider` envolve o roteador em `main.tsx`, mantém as notificações durante a navegação interna e suprime mensagens idênticas do mesmo tipo enquanto estiverem visíveis.

- Use mensagens curtas em português do Brasil, como “Rascunho salvo com sucesso.” ou “Não foi possível excluir o arquivo.”. Use `success` após a confirmação da operação, `error` em falhas, `warning` para avisos ou resultados parciais e `info` para informações.
- Trate a falha no ponto que iniciou a operação. [getOperationError](../RapidWiki.Frontend/src/api/operationError.ts) converte status HTTP, timeout e falhas de conexão em mensagens seguras, aceita um contexto para HTTP 400 e retorna `null` em cancelamentos. Use mensagens locais para validações e evite exibir o corpo de erro bruto da API.
- Preserve mensagens de campo, indicadores de carregamento e diálogos de confirmação. Consultas comuns e salvamentos automáticos ficam sem notificações de sucesso. Quando uma alteração for seguida de nova consulta, trate cada resultado conforme sua operação. Para envios em lote, apresente um resultado consolidado e mantenha os detalhes junto ao controle.
- Permissões e vínculos de usuário são gravados na mesma operação de edição. Rascunhos novos e revisões compartilham a operação de publicação, com a mensagem “Procedimento publicado com sucesso.” quando o formulário estava em rascunho. O descarte usa a indicação da versão publicada disponível na lista.

## Estilos e build

O `AppLayout` pinta o fundo principal com `data-rw-canvas`. O atributo `data-rw-theme` fornece tokens de tema também aos menus e diálogos montados em portais. Os contêineres de página são transparentes e os componentes usam superfícies semânticas quando precisam delimitar conteúdo ou interação. O editor e os módulos legados continuam a usar os tokens de [variables.css](../RapidWiki.Frontend/src/styles/variables.css).

Páginas e componentes usam CSS Modules, com base e variáveis em `src/styles/`. O editor também usa SCSS modularizado por componente, extensão e nó. `vite.config.ts` carrega o plugin React e resolve `@` para `src/`.

`npm run build` executa `tsc -b && vite build` e produz `dist/`. `npm run lint` executa ESLint, e `npm run preview` serve o build localmente. Use [Desenvolvimento](development.md) para ambiente e comandos e [Publicação](deployment.md) para a integração de produção.

## Recuperação de senha

`/forgot-password` e `/reset-password` são públicas e reutilizam os estilos do login e Axios. O pedido de link exibe a resposta genérica da API. O formulário de redefinição lê o fragmento, limpa a URL, valida os campos e volta ao login com toast após a confirmação. Links inválidos, expirados ou já usados oferecem acesso a uma nova solicitação. O token permanece apenas na memória da página e o referrer da tela usa `no-referrer`.

## Mural de avisos

Abra **Mural de avisos** no menu para consultar comunicados recentes, pesquisar por título ou conteúdo e filtrar por categoria ou prioridade. **Recentes** inclui publicações dos últimos 60 dias e avisos fixados. O **Histórico** reúne todos os avisos publicados que a conta pode ler. Cada linha mostra remetente, assunto, data, prioridade e, quando aplicável, fixação e ciência pendente. A categoria preenche a linha secundária quando a resposta não traz prévia. No detalhe, o assunto precede remetente, data, versão e público. O público é mostrado como todas as contas ativas ou destinatários selecionados, conforme o aviso. A categoria e os indicadores de prioridade, fixação e agendamento ficam no cabeçalho, e o corpo mantém as quebras de linha do texto publicado.

Em **Gerenciar avisos**, editores, gestores e administradores encontram os comunicados do seu escopo, incluindo rascunhos e agendamentos. O formulário pré-seleciona pessoas ao escolher departamentos e cargos e permite marcar e desmarcar destinatários individualmente. Salve como rascunho para publicar pela tela de detalhe ou informe data e hora locais para agendar. Rascunhos e agendamentos pendentes podem ser excluídos. Avisos publicados permanecem no Histórico. Ao alterar título, conteúdo ou prioridade, o formulário publica uma nova versão com a mesma categoria e o mesmo público. [Contrato da API](api.md#mural-de-avisos)

No formulário de um aviso manual, marque **Solicitar confirmação de ciência** antes de publicar para acompanhar a confirmação dos destinatários. A abertura do detalhe registra uma visualização. Ao final do texto, use **Confirmar ciência** para confirmar a versão que está na tela. O estado de ciência fica na mesma área após a confirmação. A aba **Ciência pendente** inclui as versões atuais ainda não confirmadas, mesmo quando a publicação original tem mais de 60 dias.

Em **Versões e indicadores**, o autor e quem tiver autorização de gestão e consulta podem selecionar uma versão para ver o texto publicado, os totais, os percentuais e as datas por destinatário. A ação **Histórico** de cada pessoa mostra suas interações ao longo das versões.

O retorno ao mural recupera a seção, os filtros e a página de origem. O formulário permite buscar procedimentos publicados ou GMUDs quando a conta pode consultá-los. Também é possível informar o identificador do recurso. A versão e a página dos indicadores ficam na URL. A central mantém a lista e o foco durante a atualização da página atual em segundo plano.

### Versões publicadas

A aba **Versões** das páginas de procedimento e mapa mental apresenta número,
data e publicador. Ao abrir uma versão, a tela usa os mesmos leitores estáticos
da publicação atual. A navegação usa `aba=versoes` e preserva os parâmetros
de origem da página. A interface indica a V1 legada, a data de captura e a
ausência da data e do responsável pela publicação original.

### Atividades

Use **Atividades** nas páginas de procedimentos e mapas mentais ou na tela de
edição e revisão. A aba lista ações por ordem decrescente, com ator e data,
e oferece navegação entre páginas. A API determina quais eventos o usuário
pode consultar. O componente usa a navegação, os botões e os avisos do Design
System.
