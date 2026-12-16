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

`AuthProvider` também consulta `me` ao iniciar a SPA. Sem sessão, o layout protegido redireciona para `/login`. Se `DeveAlterarSenha` estiver ativo, `ProtectedRoute` redireciona para `/change-password`. O backend valida a troca via Identity, limpa a marca no domínio e salva em transação. A tela confirma a troca com uma notificação, consulta novamente `GET /auth/me` e redireciona pelo roteador conforme o perfil atualizado. A exigência de troca está na guarda da SPA. Os endpoints não usam uma política global para essa marca. O logout chama `POST /auth/sign_out` e o frontend limpa o usuário em memória.

No login e na restauração da sessão, o serviço valida os campos de `GET /auth/me` antes de repassar o perfil ao contexto. O mapeamento usa `nome` como `name` e `deveAlterarSenha` como `mustChangePassword`. Durante a restauração, a guarda exibe a tela de carregamento. Se a consulta falhar ou o corpo vier fora do contrato, o contexto fica sem usuário.

## Acesso a mapas mentais

A edição exige acesso a todos os departamentos oficiais e da revisão, com acesso global para Admin. A leitura publicada exige ao menos um departamento em comum. Veja [autorização do módulo](mind-maps.md#autorização-e-revisão).

## Perfis e escopo de acesso

| Perfil | Acesso observado |
| --- | --- |
| `Admin` | Gerencia contas, roles e departamentos. Tem acesso global nas consultas de procedimentos e arquivos e pode gerenciar procedimentos, rascunhos e exclusão de arquivos. |
| `Editor` | Cria e gerencia procedimentos e rascunhos. Consultas e seleção do procedimento a editar aplicam os vínculos de departamento para quem não é Admin. |
| `User` | Consulta procedimentos publicados e arquivos acessíveis pelos departamentos associados. |

A API usa políticas nomeadas de operação nos controllers e no hub de mapas mentais, com a sessão e as roles do Identity. Confira as chaves, rotas e verificações de recurso na [matriz de permissões](permissions.md). Handlers e repositórios complementam o controle usando o usuário atual, o status e os vínculos de departamento. O endpoint de seleção de departamentos para procedimentos retorna todos os departamentos para `Admin` e `Editor`. A lista de departamentos da navegação retorna os vínculos do usuário sem acesso global.

Na GMUD, `Admin` e `Editor` criam, editam as próprias GMUDs e criam GMUDs de correção. Não há aprovação de gestor na GMUD normal: quem valida o plano e comenta a execução são os validadores apontados na GMUD, `Admin` ou `Editor`, exceto o solicitante, o responsável técnico e os executores. O responsável técnico e os executores, que podem ter qualquer perfil, operam a execução (iniciar, registrar passos e comunicações e encerrar). Qualquer usuário autenticado consulta todas as GMUDs e registra ocorrências até 10 dias após a conclusão. As rotas de validação e execução exigem só a sessão; o domínio confere perfil e vínculo com a GMUD, e o histórico registra o papel de quem agiu. Veja [GMUD](gmud.md#papéis).

A marca **Gerente** do cadastro de usuário (`Usuarios.Gerente`, editada por `Admin` na Administração) é independente do perfil e serve só à GMUD: apenas usuários marcados aprovam a GMUD emergencial depois da execução. Ela é lida do banco a cada requisição da GMUD, então vale sem novo login.

A tela de envio de arquivos é restrita a `Admin`, mas o endpoint de upload exige somente autenticação. Upload e leitura de imagens também exigem autenticação no controller e usam armazenamento por nome. Os filtros por departamento de listagem e download de arquivos são aplicados separadamente dos endpoints de imagem. Veja [API](api.md) para a permissão de cada rota.

## Referências no código

- [Serviço de autenticação](../RapidWiki.Backend/RapidWiki.Infrastructure/Services/AuthenticationService.cs) e [configuração do cookie](../RapidWiki.Backend/RapidWiki.Infrastructure/DependencyInjection.cs)
- [Roles da aplicação](../RapidWiki.Backend/RapidWiki.Application/Common/Authorization/Roles.cs) e [adaptador de claims](../RapidWiki.Backend/RapidWiki.Api/Authentication/CurrentUser.cs)
- [Serviço de sessão do frontend](../RapidWiki.Frontend/src/services/authService.ts), [provider](../RapidWiki.Frontend/src/contexts/AuthProvider.tsx) e [guarda de rotas](../RapidWiki.Frontend/src/components/ProtectedRoute/ProtectedRoute.tsx)

## Recuperação de senha

Na tela de login, **Esqueci minha senha** abre `/forgot-password`. A API valida a sintaxe e normaliza o e-mail antes de colocá-lo na fila. Para e-mails válidos, a mensagem 202 é igual para contas ativas, inativas, inexistentes e pedidos limitados por conta. A consulta e o SMTP são executados pelo trabalhador em segundo plano. A fila comporta até 128 itens pendentes em memória. Se estiver cheia, a resposta continua genérica e o novo item é descartado. Itens com mais de cinco minutos e pedidos pendentes no momento de um reinício são descartados.

O worker só emite link para contas com perfil existente e `EmailConfirmed` ativo, indicador administrativo já usado no login. O provedor de recuperação do Identity tem validade de 30 minutos e usa Data Protection. O link leva a `/reset-password` na origem configurada. E-mail e token Base64 URL ficam no fragmento do navegador, que a página remove do histórico após a leitura. A tela tem política de referrer `no-referrer`.

O Identity verifica a conta, o token e a política de senha. A redefinição substitui a senha e o Security Stamp, invalidando a reutilização do token. A atualização da senha e a limpeza de `DeveAlterarSenha` são atômicas. O navegador que conclui a operação volta ao login sem sessão. Em outros navegadores, o ticket antigo é revogado na revalidação do Security Stamp, feita por padrão a cada 30 minutos em requisições autenticadas. A notificação de segurança por e-mail é enfileirada depois da confirmação no banco.

Por padrão, a solicitação aceita um pedido por conta por minuto e cinco por hora. Por IP, há janelas de 15 minutos com 40 pedidos de link e 60 de redefinição em contadores separados. A API devolve 429 no limite por IP e mantém a resposta genérica 202 no limite por conta. Os contadores são por processo e não alteram o bloqueio da conta.
