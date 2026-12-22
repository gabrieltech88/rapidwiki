using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    public partial class MigracaoHistoricaV130 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // O DDL do MySQL faz commit implícito. Separe-o do DML e do registro no histórico do EF.
            migrationBuilder.Sql("""
                ALTER TABLE VersoesPublicadas
                    MODIFY PublicadorId char(36) COLLATE ascii_general_ci NULL,
                    MODIFY PublicadoEm datetime(6) NULL,
                    MODIFY NomePublicador longtext CHARACTER SET utf8mb4 NULL,
                    ADD CapturadoEm datetime(6) NULL;
                """, suppressTransaction: true);

            migrationBuilder.Sql("""
                ALTER TABLE AtividadesConteudo ADD Legado tinyint(1) NOT NULL DEFAULT FALSE;
                """, suppressTransaction: true);

            // AddContentAccess já manteve a visibilidade departamental dos procedimentos.
            migrationBuilder.Sql("""
                INSERT INTO VersoesPublicadas
                    (Id, ProcedimentoId, Numero, Titulo, Descricao, Conteudo, AutorId, NomeAutor,
                     NivelMinimo, NivelRestricao, RestritoPorId, CapturadoEm)
                SELECT UUID(), p.Id, 1, p.Titulo, p.Descricao, p.Conteudo, p.AutorId, u.Nome,
                    p.NivelMinimo, p.NivelRestricao, p.RestritoPorId, UTC_TIMESTAMP(6)
                FROM Procedimentos p
                JOIN Usuarios u ON u.Id = p.AutorId
                WHERE p.Status = 1 AND p.NumeroPublicacao = 0
                  AND NOT EXISTS (SELECT 1 FROM VersoesPublicadas v WHERE v.ProcedimentoId = p.Id);
                """);

            migrationBuilder.Sql("""
                INSERT INTO VersoesPublicadasDepartamentos (VersaoId, DepartamentoId, Nome)
                SELECT v.Id, d.Id, d.Nome
                FROM VersoesPublicadas v
                JOIN ProcedimentoDepartamentos pd ON pd.ProcedimentosId = v.ProcedimentoId
                JOIN Departamentos d ON d.Id = pd.DepartamentosId
                WHERE v.CapturadoEm IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM VersoesPublicadasDepartamentos vd
                    WHERE vd.VersaoId = v.Id AND vd.DepartamentoId = d.Id);
                """);

            // Preserve referências retiradas de publicações futuras com o mesmo vínculo usado pelo repositório.
            migrationBuilder.Sql("""
                INSERT INTO VersoesPublicadasArquivos (VersaoId, ArquivoId)
                SELECT v.Id, a.Id
                FROM VersoesPublicadas v
                JOIN Arquivos a ON REGEXP_LIKE(v.Conteudo, CONCAT('/arquivo/download_arquivo/', a.Id,
                    '($|[[:space:]"''<>()?#]|', CHAR(92), '[|', CHAR(92), '])'), 'i')
                WHERE v.CapturadoEm IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM VersoesPublicadasArquivos va WHERE va.VersaoId = v.Id AND va.ArquivoId = a.Id);
                """);

            migrationBuilder.Sql("""
                UPDATE Procedimentos p
                JOIN VersoesPublicadas v ON v.ProcedimentoId = p.Id AND v.Numero = 1
                SET p.NumeroPublicacao = 1
                WHERE v.CapturadoEm IS NOT NULL AND p.NumeroPublicacao = 0;
                """);

            // Apenas autor e horário da criação são históricos. Os vínculos servem ao acesso atual.
            migrationBuilder.Sql("""
                INSERT INTO AtividadesConteudo
                    (ProcedimentoId, AutorId, NivelAutor, NivelMinimo, RestritoPorId, Versao,
                     AtorId, Ator, OcorridoEm, Acao, ExigeEdicao, Legado)
                SELECT p.Id, p.AutorId, p.NivelAutor, p.NivelMinimo, p.RestritoPorId, 0,
                    p.AutorId, u.Nome, p.CriadoEm, 'Criacao', p.Status = 0, TRUE
                FROM Procedimentos p
                JOIN Usuarios u ON u.Id = p.AutorId
                WHERE NOT EXISTS (
                    SELECT 1 FROM AtividadesConteudo a WHERE a.ProcedimentoId = p.Id AND a.Acao = 'Criacao');
                """);

            migrationBuilder.Sql("""
                INSERT INTO AtividadesConteudoDepartamentos (AtividadeId, DepartamentoId)
                SELECT a.Id, pd.DepartamentosId
                FROM AtividadesConteudo a
                JOIN ProcedimentoDepartamentos pd ON pd.ProcedimentosId = a.ProcedimentoId
                WHERE a.Legado AND NOT EXISTS (
                    SELECT 1 FROM AtividadesConteudoDepartamentos ad
                    WHERE ad.AtividadeId = a.Id AND ad.DepartamentoId = pd.DepartamentosId);
                """);

            // O Identity já revalida o selo em cada requisição. O seed não precisa rotacioná-lo.
            migrationBuilder.Sql("UPDATE AspNetUsers SET SecurityStamp = HEX(RANDOM_BYTES(20));");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Permite regressão de schema em bancos de teste vazios de histórico legado.
            // Com dados legados, o formato anterior perderia a proveniência. Restaure o backup.
            migrationBuilder.Sql("""
                CREATE TEMPORARY TABLE MigracaoHistoricaV130Reversivel (PodeReverter bool NOT NULL CHECK (PodeReverter = TRUE));
                """);
            migrationBuilder.Sql("""
                INSERT INTO MigracaoHistoricaV130Reversivel
                SELECT NOT EXISTS (SELECT 1 FROM VersoesPublicadas WHERE CapturadoEm IS NOT NULL)
                    AND NOT EXISTS (SELECT 1 FROM AtividadesConteudo WHERE Legado);
                """);
            migrationBuilder.Sql("DROP TEMPORARY TABLE MigracaoHistoricaV130Reversivel;");

            migrationBuilder.Sql("""
                ALTER TABLE VersoesPublicadas
                    MODIFY PublicadorId char(36) COLLATE ascii_general_ci NOT NULL,
                    MODIFY PublicadoEm datetime(6) NOT NULL,
                    MODIFY NomePublicador longtext CHARACTER SET utf8mb4 NOT NULL,
                    DROP COLUMN CapturadoEm;
                """, suppressTransaction: true);

            migrationBuilder.Sql("""
                ALTER TABLE AtividadesConteudo DROP COLUMN Legado;
                """, suppressTransaction: true);
        }
    }
}
