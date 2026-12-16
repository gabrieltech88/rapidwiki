using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HierarchicalRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve the highest existing native access and use RoleId to break ties.
            migrationBuilder.Sql(
                """
                DELETE lowerMembership
                FROM AspNetUserRoles lowerMembership
                JOIN AspNetUserRoles higherMembership ON higherMembership.UserId = lowerMembership.UserId
                JOIN AspNetRoles lowerRole ON lowerRole.Id = lowerMembership.RoleId
                JOIN AspNetRoles higherRole ON higherRole.Id = higherMembership.RoleId
                WHERE
                    (CASE lowerRole.NormalizedName WHEN 'ADMIN' THEN 3 WHEN 'EDITOR' THEN 2 ELSE 1 END,
                     lowerMembership.RoleId) <
                    (CASE higherRole.NormalizedName WHEN 'ADMIN' THEN 3 WHEN 'EDITOR' THEN 2 ELSE 1 END,
                     higherMembership.RoleId)
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO AspNetUserRoles (UserId, RoleId)
                SELECT u.Id, r.Id FROM AspNetUsers u
                JOIN AspNetRoles r ON r.NormalizedName = 'USER'
                WHERE NOT EXISTS (SELECT 1 FROM AspNetUserRoles m WHERE m.UserId = u.Id)
                """);

            // A custom role with the future native name keeps its ID and legacy access.
            migrationBuilder.Sql(
                """
                UPDATE AspNetRoles
                SET Name = CONCAT('Gestor legado ', Id), NormalizedName = CONCAT('GESTOR LEGADO ', UPPER(Id))
                WHERE NormalizedName = 'GESTOR'
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_UserId",
                table: "AspNetUserRoles",
                column: "UserId",
                unique: true);

            migrationBuilder.Sql(
                """
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT r.Id, 'rapidwiki:role-level', CASE r.NormalizedName WHEN 'ADMIN' THEN 'admin' WHEN 'EDITOR' THEN 'editor' ELSE 'leitor' END FROM AspNetRoles r
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'arquivos.enviar-imagem' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'arquivos.consultar-imagem' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'arquivos.enviar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'arquivos.listar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'arquivos.baixar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'sessao.consultar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'sessao.alterar-senha' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'sessao.sair' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.listar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.listar-favoritos' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.adicionar-favorito' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.remover-favorito' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.listar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.consultar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.exportar-pdf' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.listar-ambientes' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.aprovar-emergencial' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.iniciar-execucao' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.registrar-passo' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.registrar-comunicacao' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.registrar-validacao' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.encerrar-execucao' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.registrar-avaliacao' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.registrar-ocorrencia' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.listar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.consultar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.exportar-pdf' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.exportar-svg' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.listar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.consultar' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.exportar-pdf' FROM AspNetRoles r WHERE 1 = 1
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.listar-para-procedimento' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.listar-participantes' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.criar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.atualizar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.excluir' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.enviar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'gmuds.cancelar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.consultar-edicao' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.criar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.iniciar-revisao' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.atualizar-revisao' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.publicar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.descartar-revisao' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.excluir' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'mapas-mentais.colaborar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.criar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.consultar-edicao' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.listar-rascunhos' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.atualizar' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.excluir' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'procedimentos.excluir-rascunho' FROM AspNetRoles r WHERE r.NormalizedName IN ('ADMIN', 'EDITOR')
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.listar-roles' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.editar-role' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'arquivos.excluir' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.criar-role' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.criar-usuario' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.consultar-politica-senha' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.atualizar-usuario' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.alterar-status-usuario' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'administracao.listar-usuarios' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.criar' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.atualizar' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                UNION ALL
                SELECT r.Id, 'rapidwiki:permission', 'departamentos.excluir' FROM AspNetRoles r WHERE r.NormalizedName = 'ADMIN'
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM AspNetRoleClaims WHERE ClaimType IN ('rapidwiki:role-level', 'rapidwiki:permission')");
            migrationBuilder.DropIndex(
                name: "IX_AspNetUserRoles_UserId",
                table: "AspNetUserRoles");
        }
    }
}
