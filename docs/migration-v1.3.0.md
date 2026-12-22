# Migração da RapidWiki v1.2.1 para v1.3.0

A origem deste roteiro é o MySQL 8.0.35 com
**20261214150223_GmudDocumentacoesEComunicacaoUsuario** como última migration.
Use os artefatos da mesma revisão para a API e a SPA. O ensaio final requer
uma cópia autorizada do banco e do armazenamento, isolada da produção, com
SMTP desabilitado ou apontando para um coletor local.

## Migrations e histórico

| Migrations | Efeito relevante |
| --- | --- |
| HierarchicalRoles | Mantém Admin, Editor e User com os novos níveis. O seed cria Gestor sem atribuições. A migration resolve múltiplas roles por precedência e preenche contas sem role quando User existe. Confira esses casos antes da execução. |
| AddCommunicationOutbox, AddCategoriasAvisos, AddNotificationCenter, AddGmudNotificationMatrix | Preparam categorias, comunicação e entregas. A captura histórica não usa esses fluxos. |
| GmudParticipantes, AddGmudCatalog, AddGmudFinalAdjustments | Preservam associações a usuários e materializam catálogos a partir de tipos, ambientes e indicadores de impacto. Ambientes históricos fora do catálogo entram como opções inativas. Responsáveis de passos registrados em texto permanecem em texto. Gestores envolvidos e departamentos impactados começam vazios. |
| AddAuditoriaAdministrativa, AddContentAccess, AddProcedureApproval, EncaminhamentoRevisaoProcedimento | Introduzem controles de edição, visibilidade e aprovação. A leitura dos publicados legados mantém o acesso departamental. A edição usa as novas regras. |
| AddMuralAvisos, AddCienciaAvisos, AddCategoriaAvisoAutomatico | Preparam mural, solicitações de ciência e categoria automática para publicações futuras. |
| AddVersoesPublicadas, AddAtividadesConteudo | Criam snapshots, vínculos e histórico. |
| 20261222124112_MigracaoHistoricaV130 | Captura V1 de publicados com contador zero e sem versões, registra a criação original quando o evento está ausente. |

A V1 legada copia conteúdo, autoria, visibilidade e departamentos vigentes.
Guarda a data UTC da captura. Data original de publicação, publicador e
aprovação ficam nulos. O contador passa a 1 e a próxima publicação pelo fluxo
de revisão cria a V2. Versões existentes, inclusive de mapas mentais, conservam
seus metadados.

O evento de criação usa AutorId e CriadoEm. Nome e vínculos de departamento
refletem os dados disponíveis na migração e servem ao controle de acesso. A
revisão e a publicação numerada do evento ficam vazias. O status 0 representa
rascunho e o 1, publicado. A migração não cria eventos de edição, aprovação ou
publicação, nem avisos, notificações, e-mails ou solicitações de ciência.

O ticket de autenticação da v1.3.0 exige um marcador gravado no novo login.
A API rejeita os tickets anteriores. Os selos de segurança das contas e das
aprovações vigentes são preservados, e um reinício com a mesma configuração
continua aceitando tickets da v1.3.0 dentro do prazo de validade.

As imagens continuam nas URLs existentes. A leitura depende de acesso ao
procedimento, rascunho ou snapshot que referencia a imagem. Os links de
download continuam sujeitos ao controle do próprio arquivo. A V1 protege de
exclusão os arquivos cadastrados que seu conteúdo referencia.

## Inventário antes da migração

Execute as consultas com uma conta de leitura e guarde a saída com o backup.
Compare os registros por ID e os vínculos por chave composta.

    SELECT VERSION();
    SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;
    SELECT r.Name, COUNT(m.UserId) FROM AspNetRoles r
      LEFT JOIN AspNetUserRoles m ON m.RoleId = r.Id GROUP BY r.Id, r.Name;
    SELECT u.Id, COUNT(m.RoleId) FROM AspNetUsers u
      LEFT JOIN AspNetUserRoles m ON m.UserId = u.Id GROUP BY u.Id HAVING COUNT(m.RoleId) <> 1;
    SELECT Name FROM AspNetRoles WHERE NormalizedName NOT IN ('ADMIN', 'EDITOR', 'USER');
    SELECT EmailConfirmed, COUNT(*) FROM AspNetUsers GROUP BY EmailConfirmed;
    SELECT COUNT(*) FROM Departamentos;
    SELECT COUNT(*) FROM UsuarioDepartamentos;
    SELECT Status, COUNT(*) FROM Procedimentos GROUP BY Status;
    SELECT COUNT(*) FROM ProcedimentoDepartamentos;
    SELECT COUNT(*) FROM ProcedimentosRascunhos;
    SELECT COUNT(*) FROM Arquivos;
    SELECT COUNT(*) FROM ArquivosDepartamentos;
    SELECT COUNT(*) FROM MapasMentais;
    SELECT Status, Tipo, COUNT(*) FROM Gmuds GROUP BY Status, Tipo;
    SELECT COUNT(*) FROM GmudExecutores;
    SELECT COUNT(*) FROM GmudValidadores;
    SELECT COUNT(*) FROM GmudHistorico;
    SELECT COUNT(*) FROM GmudPassos;
    SELECT COUNT(*) FROM GmudComunicacoes;
    SELECT COUNT(*) FROM GmudOcorrencias;
    SELECT Id FROM Gmuds WHERE NOT JSON_VALID(AmbientesAfetados);

Depois de confirmar JSON válido, verifique que cada valor é um array de
strings e que os nomes têm até 120 caracteres. Investigue nomes equivalentes
pela collation do catálogo, incluindo diferenças de maiúsculas, acentos ou
espaços. Revise casos de roles extras, sem role ou com múltiplas roles antes
da atualização. Compare de forma protegida os hashes de senha por ID.
Registre contagens, vínculos, checksums de armazenamento e divergências sem
expor dados de conta, credenciais ou conteúdo interno.

## Script e execução controlada

Use .NET 10 e dotnet-ef 9. Configure ConnectionStrings__DefaultConnection para
o MySQL isolado antes de gerar o script. O projeto usa a detecção de versão
do provedor durante os comandos do EF.

    dotnet ef migrations script \
      20261214150223_GmudDocumentacoesEComunicacaoUsuario \
      20261222124112_MigracaoHistoricaV130 \
      --project RapidWiki.Backend/RapidWiki.Infrastructure \
      --startup-project RapidWiki.Backend/RapidWiki.Api \
      --output rapidwiki-ef.sql

O Pomelo emite alguns comandos SQL manuais das migrations anteriores sem
o delimitador de instrução. Para este intervalo, finalize os blocos emitidos
com o comando abaixo. Revise o diff entre o script bruto e o final. As
diferenças esperadas são os delimitadores e a codificação UTF-8 sem BOM.

    python3 - rapidwiki-ef.sql rapidwiki-v1.2.1-v1.3.0.sql <<'PYTHON'
    import re
    import sys
    from pathlib import Path

    origem, destino = map(Path, sys.argv[1:])
    blocos = origem.read_text(encoding="utf-8-sig").strip().split("\n\n")
    for indice, bloco in enumerate(blocos):
        if not bloco.rstrip().endswith(";"):
            assert re.match(r"^(?:START TRANSACTION;\n)?(?:INSERT INTO|UPDATE|DELETE) ", bloco)
            blocos[indice] = bloco.rstrip() + ";"
    destino.write_text("\n\n".join(blocos) + "\n", encoding="utf-8")
    PYTHON

Compare a última migration do destino com a origem do script. Para um banco
de desenvolvimento mais recente, gere o script a partir da última migration
aplicada. O histórico do EF protege chamadas repetidas de MigrateAsync após
uma execução concluída.

1. Reserve a janela de manutenção, pare a API e interrompa os demais escritores
   do banco e do armazenamento. Faça e confira o backup consistente.
2. Com a API parada, aplique o script revisado com o cliente MySQL sem
   a opção de continuar após erros. Guarde saída e código de retorno. O DDL
   do MySQL faz commits implícitos. A complementar separa o DDL do
   preenchimento histórico. Uma falha pode deixar o schema à frente do
   histórico do EF. Mantenha a API parada, preserve os diagnósticos e
   restaure o backup antes de reaplicar um script corrigido.
3. Compare o histórico e as consultas pós-migração. Aponte o seed para o
   e-mail de um administrador existente. A API executa MigrateAsync e depois
   SeedAsync antes de aceitar requisições. Com o script aplicado, a primeira
   etapa deve encontrar o schema atualizado. O seed cria papéis nativos
   ausentes e pode criar uma conta inicial se o e-mail configurado não existir.
4. Inicie a API com o acesso externo bloqueado. Verifique login novo, rejeição
   de cookie anterior, leitura departamental, V1, imagens e GMUD. Repita a
   inicialização controlada com o mesmo caminho da aplicação e as mesmas
   chaves de proteção de dados. Confirme que a sessão nova continua válida.
   No ensaio isolado, publique uma V2 e conclua a avaliação de uma GMUD
   legada. Libere API e SPA juntas quando as verificações forem aprovadas.

## Backup, restauração e rollback

Com os escritores parados, guarde a versão anterior dos artefatos e a
configuração operacional protegida. Exporte banco e armazenamento na mesma
janela. As variáveis BANCO_RAPIDWIKI e BACKUP_RAPIDWIKI indicam o banco de
origem e o diretório protegido. Use login paths configurados localmente.

    umask 077
    mysqldump --login-path=rapidwiki-backup --single-transaction --no-tablespaces \
      --set-gtid-purged=OFF --routines --triggers --events "$BANCO_RAPIDWIKI" \
      > "$BACKUP_RAPIDWIKI/rapidwiki.sql"
    tar -C /var/lib/rapidwiki -cpf "$BACKUP_RAPIDWIKI/armazenamento.tar" images files
    (cd "$BACKUP_RAPIDWIKI" && sha256sum rapidwiki.sql armazenamento.tar > SHA256SUMS)

Registre a collation com SHOW CREATE DATABASE e as permissões do serviço nos
diretórios. Verifique os checksums e ensaie a restauração em um schema vazio
com a collation original e um diretório de armazenamento separado.

    (cd "$BACKUP_RAPIDWIKI" && sha256sum -c SHA256SUMS)
    mysql --login-path=rapidwiki-ensaio "$BANCO_ENSAIO" < "$BACKUP_RAPIDWIKI/rapidwiki.sql"
    tar -C "$ARMAZENAMENTO_ENSAIO" -xpf "$BACKUP_RAPIDWIKI/armazenamento.tar"

No rollback autorizado, pare a v1.3.0 e preserve uma cópia do estado que
falhou para diagnóstico. Restaure o banco e os arquivos do mesmo backup e
volte os artefatos e a configuração da v1.2.1. Confira contagens, chaves,
permissões e bytes, e teste a aplicação antes de reabrir o acesso. Dados
gravados após o backup exigem conciliação com o mantenedor. O retorno dos
binários deixa o schema da v1.3.0 ativo. Use o backup para recuperar o schema,
os dados e o estado das sessões de antes da migração.

## Critérios pós-migração

Repita o inventário e compare IDs, autoria, grupos, vínculos, hashes de senha,
estados, catálogos, histórico, passos e comunicações. Confira a preservação
dos selos de segurança e das aprovações em andamento. Confirme Gestor sem
membros em bancos vindos da v1.2.1. Em bancos mistos, compare papéis e
snapshots existentes antes da atualização.

Na origem v1.2.1, rode as consultas abaixo antes dos testes que criam
atividade. As três primeiras verificam anomalias e devem retornar zero
linhas. As contagens finais devem ser zero para o inventário esperado.

    SELECT p.Id
    FROM Procedimentos p
    LEFT JOIN VersoesPublicadas v ON v.ProcedimentoId = p.Id AND v.Numero = 1
    WHERE p.Status = 1 AND (
        p.NumeroPublicacao <> 1 OR v.Id IS NULL OR v.CapturadoEm IS NULL OR
        v.PublicadorId IS NOT NULL OR v.NomePublicador IS NOT NULL OR
        v.PublicadoEm IS NOT NULL OR v.DadosAprovacao IS NOT NULL OR
        v.AutorId <> p.AutorId OR v.Titulo <> p.Titulo OR
        v.Descricao <> p.Descricao OR v.Conteudo <> p.Conteudo OR
        v.NivelMinimo <> p.NivelMinimo OR v.NivelRestricao <> p.NivelRestricao OR
        NOT (v.RestritoPorId <=> p.RestritoPorId)
    );
    SELECT p.Id
    FROM Procedimentos p LEFT JOIN AtividadesConteudo a ON a.ProcedimentoId = p.Id
    GROUP BY p.Id, p.AutorId, p.CriadoEm
    HAVING COUNT(a.Id) <> 1 OR SUM(a.Legado AND a.Acao = 'Criacao'
        AND a.AutorId = p.AutorId AND a.AtorId = p.AutorId AND a.OcorridoEm = p.CriadoEm) <> 1;
    SELECT pd.ProcedimentosId, pd.DepartamentosId
    FROM ProcedimentoDepartamentos pd
    JOIN AtividadesConteudo a ON a.ProcedimentoId = pd.ProcedimentosId AND a.Legado
    LEFT JOIN AtividadesConteudoDepartamentos ad
        ON ad.AtividadeId = a.Id AND ad.DepartamentoId = pd.DepartamentosId
    LEFT JOIN VersoesPublicadas v ON v.ProcedimentoId = pd.ProcedimentosId AND v.CapturadoEm IS NOT NULL
    LEFT JOIN VersoesPublicadasDepartamentos vd
        ON vd.VersaoId = v.Id AND vd.DepartamentoId = pd.DepartamentosId
    WHERE ad.AtividadeId IS NULL OR (v.Id IS NOT NULL AND vd.VersaoId IS NULL);
    SELECT COUNT(*) FROM Avisos;
    SELECT COUNT(*) FROM AvisoDestinatarios;
    SELECT COUNT(*) FROM CommunicationOutbox;
    SELECT COUNT(*) FROM CommunicationDeliveries;
    SELECT COUNT(*) FROM ImagemProcedimento;

Compare contagem, tamanho e checksums de imagens e arquivos com o backup.
Teste URLs com contas autorizadas e externas, inclusive em rascunhos e V1.
Confirme que o validador vinculado ainda pode avaliar uma GMUD legada em
validação da execução. Registre links inválidos ou arquivos ausentes na
origem antes de abrir o acesso.

A cópia autorizada ainda precisa confirmar inventário, nomes de ambientes,
vínculos das GMUDs, disponibilidade de arquivos e restauração no ambiente
previsto para a publicação.
