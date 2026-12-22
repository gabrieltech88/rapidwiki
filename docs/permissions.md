# Matriz de permissões da API

A chave identifica um módulo e uma operação no formato `modulo.acao`. Para operações protegidas, use a constante de [Permissions](../RapidWiki.Backend/RapidWiki.Application/Common/Authorization/Permissions.cs) em `[Authorize]` ou resolva a mesma política com `IAuthorizationService.AuthorizeAsync(usuario, httpContext, chave)`. O principal é o da sessão ASP.NET Core Identity. A política autoriza a operação. O handler, repositório ou domínio verifica se a operação é permitida sobre o recurso específico.

A matriz indica as concessões iniciais. **Sessão** corresponde às permissões padrão de Leitor e **Admin ou Editor** às permissões adicionadas em Editor e Gestor. **Admin** exige a role nativa Admin e sua permissão persistida. As políticas consultam as permissões atuais da role e negam chaves reservadas. **Público** identifica rotas existentes de login e recuperação no inventário, sem política de permissão. Rotas HTTP na matriz são relativas a `/app/v1`.

## Sessão

`SignIn`, `GetCurrentUser`, `ChangePassword`, `ForgotPassword`, `ResetPassword` e `SignOut` mantêm as verificações da conta e do Identity. Recuperação preserva o limite de requisições e as respostas existentes.

| Chave | Rota | Acesso à operação |
| --- | --- | --- |
| `sessao.entrar` | `POST /auth/sign_in` | Público |
| `sessao.consultar` | `GET /auth/me` | Sessão |
| `sessao.alterar-senha` | `PUT /auth/change_password` | Sessão |
| `sessao.solicitar-recuperacao` | `POST /auth/forgot-password` | Público |
| `sessao.redefinir-senha` | `POST /auth/reset-password` | Público |
| `sessao.sair` | `POST /auth/sign_out` | Sessão |

## Central de notificações

| Chave | Rota | Concessão inicial |
| --- | --- | --- |
| `comunicacao.consultar-notificacoes` | `GET /notifications`, `PUT /notifications/{id}/open` e SignalR `/hubs/notifications` | Sessão |
| `comunicacao.marcar-notificacoes-lidas` | `PUT /notifications/{id}/read`, `PUT /notifications/read-all` e `PUT /notifications/{id}/open` | Sessão |
| `comunicacao.receber-notificacoes` | SignalR `/hubs/notifications` | Sessão |

A abertura exige as duas permissões HTTP. A conexão e a entrega do sinal exigem consulta e recebimento vigentes. Conteúdo e ações são limitados às entregas próprias, com audiência e recurso revalidados. Admin entra automaticamente no público do canal interno, sujeito à regra de acesso do recurso. A migração habilita as três chaves nas roles nativas existentes. Roles personalizadas existentes podem receber as chaves por concessão administrativa.

## Administração

`CreateRole`, `CreateUsuario`, `UpdateUsuario`, `UpdateUsuarioStatus` e `GetUsuarios` continuam usando os fluxos existentes do Identity. A política de senha lê a configuração do Identity diretamente.

| Chave | Rota | Acesso à operação |
| --- | --- | --- |
| `administracao.criar-role` | `POST /auth/create_role` | Admin |
| `administracao.listar-roles` | `GET /auth/roles` | Admin |
| `administracao.editar-role` | `PUT /auth/roles/{id}/permissions` | Admin |
| `administracao.criar-usuario` | `POST /auth/create_user` | Admin |
| `administracao.consultar-politica-senha` | `GET /auth/password_policy` | Admin |
| `administracao.atualizar-usuario` | `PUT /auth/update_user` | Admin |
| `administracao.alterar-status-usuario` | `PUT /auth/update_user_status` | Admin |
| `administracao.gerenciar-categorias-avisos` | `GET` e `POST /administracao/categorias-avisos`, `GET`, `PUT` e `DELETE /administracao/categorias-avisos/{id}` e `PUT /administracao/categorias-avisos/{id}/status` | Admin |
| `administracao.listar-usuarios` | `GET /auth/get_users` | Admin |

## Departamentos

`GetAllDepartamentos` filtra os vínculos, com acesso global para `Admin`. Os handlers de favoritos operam sobre o próprio usuário, e adicionar favorito verifica o acesso ao departamento. `GetDepartamentosParaProcedimento` entrega o catálogo de seleção para `Admin` e `Editor`. A lista de departamentos da navegação usa os vínculos do usuário.

| Chave | Rota | Acesso à operação |
| --- | --- | --- |
| `departamentos.criar` | `POST /departamento/create_departamento` | Admin |
| `departamentos.listar` | `GET /departamento/get_all_departamentos` | Sessão |
| `departamentos.listar-favoritos` | `GET /departamento/favoritos` | Sessão |
| `departamentos.adicionar-favorito` | `PUT /departamento/{id:guid}/favorito` | Sessão |
| `departamentos.remover-favorito` | `DELETE /departamento/{id:guid}/favorito` | Sessão |
| `departamentos.atualizar` | `PUT /departamento/update_departamento` | Admin |
| `departamentos.excluir` | `DELETE /departamento/delete_departamento/{id:guid}` | Admin |
| `departamentos.listar-para-procedimento` | `GET /departamento/get_departamentos_para_procedimento` | Admin ou Editor |

## Arquivos e imagens

Listas e downloads verificam visibilidade e departamento antes de consultar o armazenamento. O upload aceita os departamentos acessíveis a quem envia. O envio de uma imagem registra quem pode usar a prévia. Ao salvar o procedimento, novas imagens ficam vinculadas ao documento. A leitura de imagens legadas exige uma versão acessível que referencie a imagem. [Acesso a conteúdos](authentication.md#acesso-a-conteúdos)

| Chave | Rota | Acesso à operação |
| --- | --- | --- |
| `arquivos.enviar-imagem` | `POST /arquivo/upload_image` | Sessão |
| `arquivos.consultar-imagem` | `GET /arquivo/image/{fileName}` | Sessão |
| `arquivos.enviar` | `POST /arquivo/upload_arquivo` | Sessão |
| `arquivos.listar` | `GET /arquivo/get_arquivos` | Sessão |
| `arquivos.baixar` | `GET /arquivo/download_arquivo/{arquivoId:guid}` | Sessão |
| `arquivos.excluir` | `DELETE /arquivo/delete_arquivo/{arquivoId:guid}` | Admin |

## Procedimentos

Listas, detalhes e rascunhos filtram o acesso no repositório. Admin tem escopo global na edição. Editor e Gestor editam procedimentos visíveis no seu escopo. Para modificar visibilidade, alterar departamentos, excluir ou descartar, continuam valendo os controles de autoria e nível da operação. Na criação e na mudança de vínculos, os departamentos selecionáveis seguem o escopo do usuário. O PDF usa a consulta de detalhe e revalida o acesso às imagens incorporadas. Links para anexos passam pelo controle da rota de download. [Acesso a conteúdos](authentication.md#acesso-a-conteúdos)

| Chave | Rota | Acesso à operação |
| --- | --- | --- |
| `procedimentos.criar` | `POST /procedimento/create_procedimento` | Admin ou Editor |
| `procedimentos.listar` | `GET /procedimento/get_procedimentos` | Sessão |
| `procedimentos.consultar` | `GET /procedimento/get_procedimento_by_id/{id:guid}` | Sessão |
| `procedimentos.exportar-pdf` | `GET /procedimento/{id:guid}/pdf` | Sessão |
| `procedimentos.consultar-edicao` | `GET /procedimento/get_procedimento_for_edit/{id:guid}` e `GET /procedimento/{id}/aprovacao` | Editor, Gestor ou Admin no escopo da revisão |
| `procedimentos.listar-rascunhos` | `GET /procedimento/get_rascunhos` | Admin ou Editor |
| `procedimentos.atualizar` | `PUT /procedimento/update_procedimento` e `POST /procedimento/{id}/aprovacao/enviar` e `POST /procedimento/{id}/aprovacao/publicar` | Admin, Gestor ou Editor |
| `procedimentos.aprovar` | `POST /procedimento/{id}/aprovacao/decisao` | Gestor que representa departamento pendente e pode consultar a revisão, ou Admin global |
| `procedimentos.excluir` | `DELETE /procedimento/delete_procedimento/{id:guid}` | Admin ou Editor |
| `procedimentos.excluir-rascunho` | `DELETE /procedimento/delete_rascunho/{id:guid}` | Admin ou Editor |

## Mapas mentais e SignalR

`MapaMentalHandler` filtra pelo status e pelos departamentos. A leitura publicada exige ao menos um departamento em comum. Edição e exportação de revisão verificam os departamentos oficiais e da revisão, com exceção para `Admin`. A exportação de PDF/SVG aplica o escopo da versão solicitada. No hub, a mesma chave cobre conexão, negociação e acesso à sessão colaborativa. `Join`, `Snapshot`, `Apply`, `Pulse` e `Lease` usam as verificações de mapa e revisão de `ColaboracaoHandler`. `Release` apenas libera bloqueio do membro da conexão, e a desconexão encerra sua participação. Os vínculos a procedimentos são projetados conforme o acesso do destinatário.

| Chave | Rota | Acesso à operação |
| --- | --- | --- |
| `mapas-mentais.listar` | `GET /mapamental` | Sessão |
| `mapas-mentais.consultar` | `GET /mapamental/{id:guid}` | Sessão |
| `mapas-mentais.exportar-pdf` | `GET /mapamental/{id:guid}/pdf` | Sessão |
| `mapas-mentais.exportar-svg` | `GET /mapamental/{id:guid}/svg` | Sessão |
| `mapas-mentais.consultar-edicao` | `GET /mapamental/{id:guid}/edicao` | Admin ou Editor |
| `mapas-mentais.criar` | `POST /mapamental` | Admin ou Editor |
| `mapas-mentais.iniciar-revisao` | `POST /mapamental/{id:guid}/revisao` | Admin ou Editor |
| `mapas-mentais.atualizar-revisao` | `PUT /mapamental/{id:guid}/revisao` | Admin ou Editor |
| `mapas-mentais.publicar` | `POST /mapamental/{id:guid}/publicacao` | Admin ou Editor |
| `mapas-mentais.descartar-revisao` | `DELETE /mapamental/{id:guid}/revisao/{revisaoId:guid}` | Admin ou Editor |
| `mapas-mentais.excluir` | `DELETE /mapamental/{id:guid}` | Admin ou Editor |
| `mapas-mentais.colaborar` | `SignalR /hubs/mind-maps` | Admin ou Editor |

## GMUD

`GetGmuds`, `GetGmudById` e `ExportarGmudPdf` preservam a leitura para usuários autenticados. Os handlers de ação e o domínio aplicam status, autoria, participação, prazo, validação e execução. Criar uma GMUD de correção usa a rota de criação e exige vínculo com uma GMUD elegível. A aprovação emergencial exige a marca `Gerente` no cadastro. Operar a execução depende do vínculo de responsável técnico ou executor. Registrar comunicação também pode ser permitido ao solicitante conforme o estado. Veja [papéis e fluxo da GMUD](gmud.md#papéis).

| Chave | Rota | Acesso à operação |
| --- | --- | --- |
| `gmuds.listar` | `GET /gmud/get_gmuds` | Sessão |
| `gmuds.consultar` | `GET /gmud/get_gmud_by_id/{id:guid}` | Sessão |
| `gmuds.exportar-pdf` | `GET /gmud/{id:guid}/pdf` | Sessão |
| `gmuds.listar-participantes` | `GET /gmud/get_usuarios` | Admin ou Editor |
| `gmuds.listar-ambientes` | `GET /gmud/get_ambientes` | Sessão |
| `gmuds.criar` | `POST /gmud/create_gmud` | Admin ou Editor |
| `gmuds.atualizar` | `PUT /gmud/update_gmud` | Admin ou Editor |
| `gmuds.excluir` | `DELETE /gmud/delete_gmud/{id:guid}` | Admin ou Editor |
| `gmuds.enviar` | `POST /gmud/{id:guid}/enviar` | Admin ou Editor |
| `gmuds.aprovar-emergencial` | `POST /gmud/{id:guid}/aprovar` | Sessão |
| `gmuds.cancelar` | `POST /gmud/{id:guid}/cancelar` | Admin ou Editor |
| `gmuds.iniciar-execucao` | `POST /gmud/{id:guid}/iniciar_execucao` | Sessão |
| `gmuds.registrar-passo` | `PUT /gmud/{id:guid}/passos/{passoId:guid}` | Sessão |
| `gmuds.registrar-comunicacao` | `PUT /gmud/{id:guid}/comunicacoes/{comunicacaoId:guid}` | Sessão |
| `gmuds.registrar-validacao` | `PUT /gmud/{id:guid}/validacao` | Sessão |
| `gmuds.encerrar-execucao` | `POST /gmud/{id:guid}/encerrar_execucao` | Sessão |
| `gmuds.registrar-avaliacao` | `PUT /gmud/{id:guid}/avaliacao` | Sessão |
| `gmuds.registrar-ocorrencia` | `POST /gmud/{id:guid}/ocorrencias` | Sessão |

## Catálogos da GMUD

| Chave | Recurso | Acesso |
| --- | --- | --- |
| `administracao.gerenciar-ambientes-gmud` | `/administracao/gmud/ambiente` | Admin |
| `administracao.gerenciar-impactos-gmud` | `/administracao/gmud/impacto` | Admin |

A consulta do formulário em `GET /gmud/catalogos` usa `gmuds.listar-ambientes`.

## Operações reservadas

Estas chaves são de funcionalidades planejadas. As políticas negam o acesso a todos os perfis, inclusive `Admin`, e nenhuma rota usa essas chaves. Os respectivos trabalhos vão definir o acesso a operações e recursos.

| Chave | Issue |
| --- | --- |
| `comunicacao.consultar-avisos` | [#55](https://github.com/gabrieltech88/rapidwiki/issues/55) |
| `comunicacao.criar-aviso` | [#55](https://github.com/gabrieltech88/rapidwiki/issues/55) |
| `comunicacao.atualizar-aviso` | [#55](https://github.com/gabrieltech88/rapidwiki/issues/55) |
| `comunicacao.publicar-aviso` | [#55](https://github.com/gabrieltech88/rapidwiki/issues/55) |
| `comunicacao.agendar-aviso` | [#55](https://github.com/gabrieltech88/rapidwiki/issues/55) |
| `comunicacao.fixar-aviso` | [#55](https://github.com/gabrieltech88/rapidwiki/issues/55) |
| `comunicacao.confirmar-ciencia` | [#59](https://github.com/gabrieltech88/rapidwiki/issues/59) |
| `comunicacao.consultar-indicadores-ciencia` | [#59](https://github.com/gabrieltech88/rapidwiki/issues/59) |
| `comunicacao.consultar-versoes-aviso` | [#59](https://github.com/gabrieltech88/rapidwiki/issues/59) |
| `administracao.gerenciar-tipos-gmud` | Tipos Normal e Emergencial fixos |
| `administracao.consultar-auditoria` | [#57](https://github.com/gabrieltech88/rapidwiki/issues/57), se houver consulta de auditoria |

O envio automático de avisos e notificações é trabalho interno das issues [#44](https://github.com/gabrieltech88/rapidwiki/issues/44), [#56](https://github.com/gabrieltech88/rapidwiki/issues/56) e [#61](https://github.com/gabrieltech88/rapidwiki/issues/61). A hierarquia e a concessão de permissões por role pertencem à [#47](https://github.com/gabrieltech88/rapidwiki/issues/47).
