# Publicação

A operação conhecida usa Linux e o serviço systemd `rapidwiki.service`. Este guia registra a geração de artefatos no monorepo e os requisitos que decorrem do código. Use a infraestrutura de produção somente em atividade autorizada.

## Backend

Gere o publish em Release, self-contained, para `linux-x64`, a partir da raiz do monorepo. Use um diretório de saída novo e vazio. Após conferir a saída, substitua a pasta `RapidWiki.Backend/RapidWiki.Api/publish/` pelo conteúdo gerado.

```sh
publish_tmp="$(mktemp -d)"
dotnet publish ./RapidWiki.Backend/RapidWiki.Api/RapidWiki.Api.csproj -c Release -r linux-x64 --self-contained true -o "$publish_tmp"
```

O publish versionado inclui o runtime .NET, `QuestPDF.dll`, `libQuestPdfSkia.so`, `libqpdf.so` e as fontes Lato. Antes de atualizar a pasta versionada, confira a arquitetura x86-64 das bibliotecas nativas, a ausência de configurações locais e o limite de 100 MiB por arquivo.

### QuestPDF em Linux x64

O QuestPDF 2026.6.0 publica binários nativos para Linux x64 e macOS ARM64. A versão declara compatibilidade com glibc 2.28 ou posterior. Os binários Linux do pacote usam glibc, `libstdc++6`, `libgcc-s1` e, para o qpdf, `zlib1g`. Lato acompanha a publicação. A fonte `fonts-dejavu-core` no Debian disponibiliza DejaVu Sans Mono para trechos de código, que também podem usar Lato. A conta `www-data` precisa ter acesso de leitura aos artefatos e fontes e acesso aos diretórios de armazenamento configurados.

O Debian 11 x86-64 tem glibc 2.31, acima do mínimo declarado pelo QuestPDF. O Debian 11 está fora da matriz de suporte do .NET 10. O publish self-contained inclui o runtime, que ainda depende de bibliotecas do sistema, inclusive ICU e uma versão do OpenSSL compatível com o runtime publicado. Em uma validação autorizada no ambiente de destino, verifique as bibliotecas com `ldd`, a inicialização do serviço e a exportação efetiva antes de usar a versão em produção.

### Licença em produção

O modo `Evaluation` é limitado a `Development`. Antes da publicação, o responsável pela Rapid Fibra deve confirmar a elegibilidade ou adquirir a licença aplicável conforme o [guia de licenciamento do QuestPDF](https://www.questpdf.com/license/guide.html). Configure `ProcedurePdf__License` no ambiente de `rapidwiki.service` com `Community`, `Professional` ou `Enterprise`, conforme a licença autorizada. Configuração ausente ou inválida fora de desenvolvimento resulta em HTTP 503 na exportação.

Se a origem recebida pela API não representar a URL pública da SPA atrás do proxy, configure `ProcedurePdf__PublicBaseUrl` como a URL base pública para resolver os links relativos. Essa configuração afeta somente links clicáveis. As imagens do PDF vêm exclusivamente do armazenamento da aplicação.

## Frontend

O build de produção usa `VITE_API_URL=/app/v1`. O valor é incorporado pelo Vite no build. Execute no frontend mantendo as demais variáveis do processo.

```powershell
cd RapidWiki.Frontend
npm ci
$env:VITE_API_URL = '/app/v1'
npm run build
```

`RapidWiki.Frontend/dist/` é versionado junto com `publish/` enquanto o CI/CD não estiver implementado. Revise o build gerado para a versão da entrega. Mudanças exclusivamente documentais dispensam novo build.

## Configuração de execução

| Área | Requisito verificável |
| --- | --- |
| API e SPA | A SPA chama `/app/v1` na própria origem em produção. A camada de hospedagem precisa servir os artefatos da SPA, encaminhar a API preservando o prefixo e permitir que uma atualização de rota da SPA carregue o `index.html`. |
| Binding da API | Defina `ASPNETCORE_URLS=http://127.0.0.1:8018` no ambiente de `rapidwiki.service`. O Apache termina TLS e encaminha a API e o Hub SignalR para esse endereço. |
| Sessão | O navegador usa o cookie da API. A configuração de TLS e do encaminhamento de requisições precisa ser conferida em conjunto com a [configuração do cookie](authentication.md). |
| MySQL | Forneça `ConnectionStrings__DefaultConnection` pela configuração do ambiente. Na inicialização, a API aplica migrations e executa seed sobre o banco selecionado. |
| Seed | Configure `Seed__AdminName` e `Seed__AdminEmail`. `Seed__AdminPassword` é necessária se a conta inicial precisar ser criada. |
| Armazenamento | Dê ao processo acesso de leitura e escrita em `Storage__ImagesPath` e `Storage__FilesPath`. Os diretórios precisam persistir entre entregas. A restauração deve considerar juntos o banco e os bytes em disco. |

Os perfis de lançamento são usados no desenvolvimento com `dotnet run`. Em produção, configure o endereço pelo ambiente do serviço e mantenha `Kestrel:Endpoints` livre de bindings conflitantes. Confirme no log que a API escuta em `127.0.0.1:8018` e que o Apache continua encaminhando `/app/v1` e o upgrade do SignalR.

Consulte [Desenvolvimento](development.md#configurar-a-api) para o significado das chaves e [Backend](backend.md#imagens-e-arquivos) para a relação entre arquivos e metadados.

## Logs diários da API e dos workers

O Serilog grava um objeto JSON por linha em `/var/lib/rapidwiki/logs/rapidwiki-AAAA-MM-DD.log` e mantém a saída no console, coletada pelo journal do systemd. A data no nome usa o fuso horário local do serviço. A primeira entrada de cada data cria o arquivo correspondente e as entradas seguintes são acrescentadas ao mesmo arquivo. A aplicação preserva os arquivos de todas as datas e o mantenedor é responsável pela limpeza após 30 dias.

Antes de uma publicação autorizada, confira `User=` e `Group=` na unidade `rapidwiki.service`. O exemplo usa `www-data` como usuário e grupo. Garanta também a travessia dos diretórios pai pela conta do serviço e a escrita no caminho caso a unidade restrinja o sistema de arquivos.

```sh
sudo install -d -m 0700 -o www-data -g www-data /var/lib/rapidwiki/logs
```

A API cria os arquivos com modo `0600` em Linux. Para diretórios e arquivos já existentes, confira o proprietário e as permissões em disco. Se precisar configurar outro diretório, defina `Logging__Directory` no arquivo de ambiente do serviço. Use um caminho persistente fora de `publish`.

Os eventos de requisição incluem método, template de rota, código HTTP, duração e identificador de correlação da API. As falhas incluem o tipo da exceção. Preserve o uso de templates e propriedades seguros nos logs de aplicação. Mantenha senhas, tokens, cookies, corpos, query strings, dados pessoais e segredos fora dos eventos.

Use `journalctl -u rapidwiki.service` para investigar falhas de gravação. A API e os workers continuam atendendo com logs no console. A gravação em arquivo é tentada novamente após um minuto, quando chega outro evento.

## Atualização e rollback

Para a atualização v1.2.1 → v1.3.0, siga o [roteiro de migração e rollback](migration-v1.3.0.md).

O repositório documenta a geração dos artefatos. A instalação no servidor, os passos associados ao `rapidwiki.service` e o rollback dependem de confirmação com o responsável pela operação. Antes de uma atualização autorizada, confirme a versão, os artefatos dos dois projetos e o impacto de migrations no MySQL. Um retorno dos binários à versão anterior não reverte automaticamente as migrations aplicadas no início da execução.

Pendências de confirmação operacional

- Unidade systemd e forma de instalação dos artefatos.
- Configuração efetiva de TLS, proxy, fallback da SPA e verificação de saúde.
- Mecanismo de injeção de configuração sensível e permissões do serviço.
- Procedimento de backup e restauração de MySQL, imagens e arquivos, incluindo como preservar a consistência entre eles.
- Sequência autorizada de atualização, validação pós-publicação e rollback, incluindo compatibilidade de schema.

## SignalR para mapas mentais

Na publicação do módulo, confira o backup e a conexão MySQL antes de iniciar o serviço. A inicialização aplica `20261210134108_AddMapasMentais` e `20261210150734_AddOperacoesColaborativas`. Confirme as duas no histórico do EF Core antes de liberar a aplicação. Verifique também a licença QuestPDF usada para exportar mapas.

A SPA em produção usa o mesmo domínio HTTPS e a base `/app/v1`. Encaminhe a negociação e o upgrade WebSocket do Hub antes de regras mais genéricas. Exemplo para Apache com `mod_proxy_http` e suporte a upgrade (2.4.47 ou posterior):

```apache
ProxyPass        "/app/v1/hubs/mind-maps" "http://127.0.0.1:8018/app/v1/hubs/mind-maps" upgrade=websocket timeout=120
ProxyPassReverse "/app/v1/hubs/mind-maps" "http://127.0.0.1:8018/app/v1/hubs/mind-maps"
```

Em versões anteriores, use `mod_proxy_wstunnel` apenas para requisições de upgrade e mantenha a negociação em HTTP. Confirme que a regra preserva caminho, host e cookie de autenticação e que o backend reconhece corretamente o protocolo HTTPS encaminhado pelo proxy. Mantenha o HTTP interno restrito à máquina e verifique a resposta `101` no navegador após autenticar. Use a origem da SPA permitida pela API. Preserve limites de timeout acima do intervalo de keepalive. Mudanças no Apache e em produção exigem autorização.

As sessões, cursores e bloqueios são efêmeros em uma única instância da API. O MySQL conserva o rascunho e recibos após reinício. O protocolo depende de uma instância para serialização e entrega de eventos. Para escalar, será necessário projetar coordenação compartilhada.

## SignalR para a central de notificações

Encaminhe também a negociação e o upgrade WebSocket da central, com as mesmas condições de TLS, origem e cookies do hub de mapas mentais.

```apache
ProxyPass        "/app/v1/hubs/notifications" "http://127.0.0.1:8018/app/v1/hubs/notifications" upgrade=websocket timeout=120
ProxyPassReverse "/app/v1/hubs/notifications" "http://127.0.0.1:8018/app/v1/hubs/notifications"
```

A inicialização aplica `20261217004209_AddNotificationCenter`. Após uma publicação autorizada, confira a negociação autenticada, o upgrade e a atualização do contador com um evento de teste. A entrega imediata a todas as conexões pressupõe uma instância da API. Em instalações com várias instâncias, a consulta periódica continua atualizando o estado persistido caso o worker processe a entrega em outra instância.

## Recuperação de senha em produção

### Variáveis de ambiente

As opções abaixo são lidas pela API. Os valores públicos do transporte e do remetente já estão em `appsettings.json`.

| Variável | Valor ou condição |
| --- | --- |
| `PasswordRecovery__FrontendUrl` | Obrigatória para enviar links de recuperação de senha e de validação de GMUD em produção. Informe a origem HTTPS oficial da SPA, sem caminho, query ou fragmento. |
| `Smtp__Password` | Obrigatória para o envio. Forneça a senha da caixa postal pelo mecanismo de segredos do serviço. |
| `Smtp__Host`, `Smtp__Port`, `Smtp__SecurityMode` | Padrões versionados `email-ssl.com.br`, `465`, `SslOnConnect`. A implementação exige TLS desde a conexão e valida o certificado. |
| `Smtp__FromAddress`, `Smtp__FromName` | Identidade pública do remetente, conforme `appsettings.json`. |
| `Smtp__Username` | Opcional quando o usuário SMTP é o próprio remetente. Na ausência do campo, usa `Smtp__FromAddress`. |
| `Smtp__Timeout` | Opcional. Prazo total da operação SMTP, em segundos. Padrão 15, intervalo aceito de 1 a 60. |
| `PasswordRecovery__TrustLoopbackProxy` | Defina `true` quando o Apache local for o único proxy de entrada. O padrão é `false`. |
| `PasswordRecovery__RequestsPerAccountPerMinute`, `PasswordRecovery__RequestsPerAccountPerHour` | Opcionais, com padrões 1 e 5. |
| `PasswordRecovery__RequestsPerIp`, `PasswordRecovery__ResetsPerIp` | Opcionais, com padrões 40 solicitações e 60 redefinições por IP, em janelas separadas de 15 minutos. |
| `DataProtection__KeysPath` | Caminho absoluto persistente fora de `publish`. Configure para preservar cookies e tokens entre publicações. |
| `DataProtection__ApplicationName` | Opcional. Use o discriminador anterior se mudar o caminho da aplicação e precisar preservar cookies e tokens existentes. Mantenha o separador final se ele fizer parte do valor original. |
| `DataProtection__CertificatePath`, `DataProtection__CertificatePassword` | Opcionais para proteger as novas chaves com PKCS#12. Forneça a senha do certificado como segredo quando exigida pelo arquivo. Preserve os certificados necessários para ler chaves anteriores. |

Mantenha as [configurações existentes da API](#configuração-de-execução), inclusive MySQL, armazenamento e seed, e a [licença QuestPDF](#licença-em-produção) quando a exportação estiver habilitada. O serviço usa o ambiente ASP.NET Core `Production` por padrão.

### Data Protection e systemd

Prepare o diretório como parte de uma publicação autorizada. O exemplo usa o usuário já configurado na unidade systemd. Caso a unidade use uma conta dinâmica, configure o diretório persistente pela própria unidade.

```sh
service_user="$(systemctl show rapidwiki.service --property=User --value)"
test -n "$service_user" && test "$service_user" != root &&
  sudo install -d -m 0700 -o "$service_user" /var/lib/rapidwiki/data-protection
```

Antes de apontar o serviço para o novo diretório, faça backup e copie as chaves existentes, mantendo a leitura restrita à conta do serviço. Confirme o discriminador e as chaves que descriptografam os cookies atuais. Use volume criptografado ou o certificado configurável para proteção em repouso.

Em um arquivo de ambiente protegido, por exemplo `/etc/rapidwiki/rapidwiki.env` com permissão `0600` e propriedade de root, mantenha as configurações do serviço. Inclua `DataProtection__KeysPath=/var/lib/rapidwiki/data-protection`, a origem HTTPS da SPA e a credencial SMTP fornecida pelo mecanismo de segredos. Se ainda não houver um arquivo de ambiente configurado, adicione um drop-in com `sudo systemctl edit rapidwiki.service`.

```ini
[Service]
EnvironmentFile=/etc/rapidwiki/rapidwiki.env
```

Depois de aprovar a publicação e preparar as chaves, execute `sudo systemctl daemon-reload` se a unidade mudou e reinicie `rapidwiki.service` na janela prevista.

### Apache e operação

Mantenha a porta 8018 inacessível diretamente aos clientes e encaminhe `/app/v1` antes do fallback para o `index.html` da SPA. No vhost HTTPS, com `mod_headers`, quando o Apache recebe a conexão diretamente do cliente, descarte `X-Forwarded-For` recebido do cliente e deixe o proxy inserir o IP real. Encaminhe o esquema HTTPS para a API. A API confia em um único salto loopback quando a opção de proxy estiver habilitada.

```apache
RequestHeader unset X-Forwarded-For early
RequestHeader set X-Forwarded-Proto "https"
ProxyAddHeaders On
```

Os links de recuperação levam à SPA e carregam os dados no fragmento, que não é enviado ao Apache. Nos logs de autenticação, use o caminho sem query string, como `%U` no lugar de `%r`, e mantenha desabilitado o registro do corpo das requisições. Preserve `no-referrer` na tela de redefinição e mantenha as rotas fora de analytics que capturem a URL completa.

Permita a saída TCP para o SMTP na porta 465. A fila é local ao processo, cabe em memória e não é recuperada após reiniciar o serviço. Uma resposta 202 confirma o recebimento da solicitação pela API. A confirmação de entrega é feita pelo destinatário. [Fluxo e limites da fila](authentication.md#recuperação-de-senha)
