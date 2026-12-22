# Autenticação e autorização

## Identidade e sessão

O ASP.NET Core Identity usa `IdentityUser<Guid>` e `IdentityRole<Guid>`, persistidos no MySQL. O perfil `Usuario` do domínio compartilha o GUID da conta de Identity e guarda nome, departamentos e `DeveAlterarSenha`. O login usa e-mail e senha. `AuthenticationService` trata `EmailConfirmed` como indicador de conta ativa. A administração de usuários atualiza esse campo para ativar ou desativar o login.

O formulário administrativo de cadastro consulta as opções efetivas de senha do Identity e indica os requisitos atendidos durante a digitação. O Identity valida a senha no servidor quando a conta é criada. [Contratos de cadastro e política de senha](api.md#usuários)

O `SignInManager` emite o cookie `RapidWiki.Auth`. A configuração usa `HttpOnly`, `SameSite=Lax`, `SecurePolicy=SameAsRequest` e validade do ticket de três horas. O login pede uma sessão não persistente. A SPA mantém o usuário no contexto React e deixa o navegador gerenciar o cookie, sem usar JWT no fluxo de login.

```mermaid
sequenceDiagram
    participant U as Navegador
    participant F as SPA React
    participant A as API
    participant I as ASP.NET Core Identity
    U->>F: Envia e-mail e senha
    F->>A: POST /app/v1/auth/sign_in
    A->>I: Verifica conta e senha
    I-->>A: Emite a sessão
    A-->>F: 200 id e role, com Set-Cookie
    F->>A: GET /app/v1/auth/me com cookie
    A-->>F: Perfil e indicador de troca de senha
    F-->>U: Abre o destino conforme a sessão
```

`AuthProvider` também consulta `me` ao iniciar a SPA. Sem sessão, o layout protegido redireciona para `/login`. Se `DeveAlterarSenha` estiver ativo, `ProtectedRoute` redireciona para `/change-password`. O backend valida a troca via Identity, limpa a marca no domínio e salva em transação. A tela confirma a troca com uma notificação e consulta novamente `GET /auth/me`. Após login e eventual troca obrigatória, a SPA retorna ao destino interno com os parâmetros e a âncora, mantendo a autorização da rota e da API. A exigência de troca está na guarda da SPA. Os endpoints não usam uma política global para essa marca. O logout chama `POST /auth/sign_out` e o frontend limpa o usuário em memória.

No login e na restauração da sessão, o serviço valida os campos de `GET /auth/me` antes de repassar o perfil ao contexto. O mapeamento usa `nome` como `name` e `deveAlterarSenha` como `mustChangePassword`. Durante a restauração, a guarda exibe a tela de carregamento. Uma resposta 401 direciona ao login quando a rota exige sessão. Falhas de rede, respostas temporárias e corpos inválidos permitem tentar verificar a sessão novamente na mesma rota.

A partir da v1.3.0, o ticket recebe um marcador de versão no login. A API rejeita tickets anteriores, e as contas voltam a entrar com as credenciais existentes. O Security Stamp permanece associado à conta e às aprovações vigentes de revisão. O marcador é fixo durante a versão, inclusive após reinicializações. [Migração v1.3.0](migration-v1.3.0.md)

A central de notificações associa um identificador à sessão do cookie. O logout revoga esse identificador no banco. Antes de enviar um sinal, o hub verifica a validade do ticket e a revogação, além da conta, do selo de segurança, das permissões vigentes e do acesso ao recurso. Tickets válidos sem identificador de notificação recebem um na próxima validação. As consultas e reconexões automáticas da central preservam a expiração do ticket. [Central de notificações](permissions.md#central-de-notificações)

## Acesso a conteúdos

Procedimentos, arquivos e mapas mentais combinam a permissão efetiva da operação, o vínculo com pelo menos um departamento associado e a visibilidade do conteúdo. Admin tem acesso global. O controle vale para consultas, buscas, URLs diretas, downloads, revisões, exportações e colaboração.

| Nível | Níveis que pode restringir | Níveis de autoria para operações que dependem da autoria |
| --- | --- | --- |
| Leitor | Nenhum | Nenhum |
| Editor | Leitor | Editor |
| Gestor | Leitor e Editor | Editor e Gestor |
| Admin | Leitor, Editor e Gestor | Todos |

O nível de autoria é registrado ao criar o conteúdo. Em procedimentos, Admin pode editar em qualquer departamento. Editor e Gestor podem editar procedimentos que conseguem visualizar, com a permissão efetiva de edição, inclusive quando outra pessoa criou o procedimento. Leitor permanece limitado à leitura. Mapas mentais e arquivos mantêm a hierarquia de autoria. Em procedimentos, as operações de visibilidade, alteração de departamentos, exclusão e descarte preservam as verificações de autoria e nível. O autor pode manter acesso individual com as permissões e o vínculo atuais, inclusive após reduzir de nível, quando a restrição foi definida pelo próprio autor. A edição ainda exige nível editorial e permissão efetiva. O nível que definiu a visibilidade controla quem pode modificá-la. A alteração vale imediatamente para a publicação e os rascunhos.

Nos conteúdos publicados que têm revisão, a edição exige ao menos um vínculo com a publicação e ao menos um com os departamentos da revisão. Adicionar ou remover vínculos exige acesso aos departamentos alterados. [Permissões por operação](permissions.md) · [Revisões de mapas mentais](mind-maps.md#autorização-e-revisão)

## Perfis e escopo de acesso

| Nível | Role nativa | Concessões iniciais |
| --- | --- | --- |
| Leitor | `User` | Permissões legadas de sessão. O identificador `User` preserva a compatibilidade com os vínculos existentes. |
| Editor | `Editor` | Leitor mais as permissões legadas de edição. |
| Gestor | `Gestor` | Editor mais a permissão de aprovação de procedimentos. |
| Admin | `Admin` | Gestor mais as operações privativas de administração. |

Cada conta tem uma única role. Em **Administração → Identidade e acesso**, o Admin cria roles personalizadas de nível Leitor, Editor ou Gestor, consulta e edita permissões, e atribui roles pelo cadastro de usuários. A criação copia as permissões padrão do código para a nova role. As edições seguintes afetam somente a role selecionada. As permissões de consulta de sessão, troca de senha e logout permanecem disponíveis para todas as roles. A role Admin e suas permissões são protegidas. O último Admin ativo não pode ter a role alterada nem ser desativado.

A claim `rapidwiki:role-level` em `AspNetRoleClaims` guarda um valor por role entre `leitor`, `editor`, `gestor` e `admin`. As permissões efetivas são claims `rapidwiki:permission`. O servidor consulta a concessão atual e o estado da conta ao autorizar operações. A troca de role e a alteração do status invalidam o selo de segurança da sessão. O hub de mapas mentais verifica a permissão no uso da conexão e antes de entregar alterações.

Após autorizar a operação, a API aplica os filtros de departamento, status, vínculo com o recurso e, nas operações que dependem da autoria, o nível do autor. As verificações de perfil editorial incluem Editor e Gestor. O acesso global continua privativo do Admin. Na GMUD, a permissão da operação e o papel exercido na mudança determinam as ações disponíveis. [Matriz de permissões](permissions.md) · [Papéis da GMUD](gmud.md#papéis)

A marca **Gerente** do cadastro de usuário (`Usuarios.Gerente`, editada por `Admin` na Administração) é independente do perfil e serve só à GMUD: apenas usuários marcados aprovam a GMUD emergencial depois da execução. Ela é lida do banco a cada requisição da GMUD, então vale sem novo login.

Os envios de arquivos exigem a permissão de upload e acesso aos departamentos selecionados. Imagens recém-enviadas ficam disponíveis para quem enviou. Ao salvar o procedimento, a leitura passa a exigir acesso a uma versão que use a imagem. [Contrato das rotas](api.md#arquivos-e-imagens)

A gestão de categorias de avisos usa a permissão `administracao.gerenciar-categorias-avisos`. O mecanismo de autorização verifica no banco a conta ativa, o vínculo atual com a role nativa Admin, o selo de segurança da sessão e a permissão da role. A promoção da permissão inclui uma migration para o Admin existente. Novas instalações recebem a permissão pelo catálogo padrão da role Admin no seed.

## Referências no código

- [Serviço de autenticação](../RapidWiki.Backend/RapidWiki.Infrastructure/Services/AuthenticationService.cs) e [configuração do cookie](../RapidWiki.Backend/RapidWiki.Infrastructure/DependencyInjection.cs)
- [Roles da aplicação](../RapidWiki.Backend/RapidWiki.Application/Common/Authorization/Roles.cs) e [adaptador de claims](../RapidWiki.Backend/RapidWiki.Api/Authentication/CurrentUser.cs)
- [Serviço de sessão do frontend](../RapidWiki.Frontend/src/services/authService.ts), [provider](../RapidWiki.Frontend/src/contexts/AuthProvider.tsx) e [guarda de rotas](../RapidWiki.Frontend/src/components/ProtectedRoute/ProtectedRoute.tsx)

## Recuperação de senha

Na tela de login, **Esqueci minha senha** abre `/forgot-password`. A API valida a sintaxe e normaliza o e-mail antes de colocá-lo na fila. Para e-mails válidos, a mensagem 202 é igual para contas ativas, inativas, inexistentes e pedidos limitados por conta. A consulta e o SMTP são executados pelo trabalhador em segundo plano. A fila comporta até 128 itens pendentes em memória. Se estiver cheia, a resposta continua genérica e o novo item é descartado. Itens com mais de cinco minutos e pedidos pendentes no momento de um reinício são descartados.

O worker só emite link para contas com perfil existente e `EmailConfirmed` ativo, indicador administrativo já usado no login. O provedor de recuperação do Identity tem validade de 30 minutos e usa Data Protection. O link leva a `/reset-password` na origem configurada. E-mail e token Base64 URL ficam no fragmento do navegador, que a página remove do histórico após a leitura. A tela tem política de referrer `no-referrer`.

O Identity verifica a conta, o token e a política de senha. A redefinição substitui a senha e o Security Stamp, invalidando a reutilização do token. A atualização da senha e a limpeza de `DeveAlterarSenha` são atômicas. O navegador que conclui a operação volta ao login sem sessão. Em outros navegadores, o ticket antigo é revogado na revalidação do Security Stamp, feita por padrão a cada 30 minutos em requisições autenticadas. A notificação de segurança por e-mail é enfileirada depois da confirmação no banco.

Por padrão, a solicitação aceita um pedido por conta por minuto e cinco por hora. Por IP, há janelas de 15 minutos com 40 pedidos de link e 60 de redefinição em contadores separados. A API devolve 429 no limite por IP e mantém a resposta genérica 202 no limite por conta. Os contadores são por processo e não alteram o bloqueio da conta.

## Mural de avisos

As permissões de comunicação do mural seguem a hierarquia de cargos e podem ser ajustadas no catálogo de permissões. Contas com acesso de consulta veem avisos publicados endereçados a elas. Editores e gestores podem criar avisos direcionados a qualquer departamento, cargo ou pessoa e gerenciam os próprios avisos. Um gestor também gerencia avisos criados por editores quando compartilha um departamento atual com o autor. Esse escopo de gestão é independente do público do aviso.

Gestores fixam avisos departamentais publicados quando todos os departamentos selecionados pertencem ao seu escopo e os destinatários com conta cadastrada fora dele são administradores. Administradores gerenciam todos os avisos e são os únicos que podem criar e fixar avisos gerais. O link de um recurso relacionado exige a autorização atual do leitor para esse recurso.

As ações de visualização e ciência exigem um destinatário da lista definitiva e uma conta ativa. Ser autor, administrador ou gestor não torna a conta destinatária. A confirmação também exige a permissão `comunicacao.confirmar-ciencia`. O autor pode consultar versões, indicadores e histórico individual. Para os demais, a API exige escopo de gestão do aviso e as permissões de atualização, de consulta de indicadores e de consulta de versões. O retorno de acompanhamento mostra nomes e horários, com IP e User-Agent restritos ao banco.
