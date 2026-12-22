using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Common.Authorization;
using RapidWiki.Application.Communication;
using RapidWiki.Application.Exceptions;
using RapidWiki.Application.Interfaces;
using RapidWiki.Application.ProcedimentoAprovacoes;
using RapidWiki.Domain.Entities;
using RapidWiki.Infrastructure.Avisos;
using RapidWiki.Infrastructure.Communication;
using RapidWiki.Infrastructure.Persistence;
using RapidWiki.Infrastructure.Services;
using RapidWiki.Tests.Gmuds;

namespace RapidWiki.Tests.Avisos;

public sealed class AvisosTests(GmudMySqlFixture banco) : IClassFixture<GmudMySqlFixture>
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    [MySqlGmudFact]
    public async Task PublicacaoAgendadaRecalculaPublicoEGravaSomenteUmaNotificacao()
    {
        var dados = await PrepararAsync();
        var clock = new Relogio();
        var publico = new PublicoAviso(false, [dados.Rede.Id, dados.Campo.Id], [dados.Leitor, dados.OutroCargo],
            [dados.Fora.Id, dados.Fora.Id, dados.Remove.Id], [dados.Remove.Id, dados.Excluido.Id]);
        var input = Input(dados.Categoria, publico) with { AgendadoPara = Agora.AddMinutes(1) };
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var id = await SalvarAsync(autor, clock, input);

        await using (var db = banco.AbrirContexto())
        {
            var repo = Repository(db, autor, clock);
            Assert.Empty(await repo.PendentesAsync(Ct));
            Assert.Null(await repo.ObterAsync(new(dados.Entra.Id, ContentAccess.Leitor), id, true, Ct));

            var entra = await db.Usuarios.Include(item => item.Departamentos).SingleAsync(item => item.Id == dados.Entra.Id);
            var campo = await db.Departamentos.FindAsync(dados.Campo.Id);
            entra.Atualizar(entra.Nome, [campo!]);
            var remove = await db.Users.FindAsync(dados.Remove.Id);
            remove!.EmailConfirmed = false;
            await db.SaveChangesAsync(Ct);
        }

        clock.Adiantar(TimeSpan.FromMinutes(2));
        await using (var primeiro = banco.AbrirContexto())
        await using (var segundo = banco.AbrirContexto())
        {
            var automatico = Repository(primeiro, autor, clock);
            var manual = Repository(segundo, autor, clock);
            Assert.Contains(id, await automatico.PendentesAsync(Ct));
            await Task.WhenAll(automatico.PublicarAgendadoAsync(id, Ct),
                manual.PublicarAsync(ContentAccess.From(autor), id, Ct));
        }

        await using (var db = banco.AbrirContexto())
        {
            var repo = Repository(db, autor, clock);
            var gravados = await db.Set<DestinatarioAviso>().Where(item => item.AvisoId == id)
                .Select(item => item.UsuarioId).ToListAsync(Ct);
            Assert.Equal(new[] { dados.Entra.Id, dados.Fora.Id, dados.Recebe.Id }.Order(), gravados.Order());
            var evento = await db.Set<OutboxEvent>().Include(item => item.Targets)
                .SingleAsync(item => item.ResourceId == id && item.ResourceKind == AvisoNotificationAccess.Kind, Ct);
            Assert.True(evento.Internal);
            Assert.False(evento.Email);
            var admins = await (from vinculo in db.UserRoles
                                join cargo in db.Roles on vinculo.RoleId equals cargo.Id
                                where cargo.NormalizedName == "ADMIN"
                                select vinculo.UserId).ToArrayAsync(Ct);
            Assert.Contains(dados.Admin.Id, admins);
            Assert.Equal(gravados.Union(admins).Order(), evento.Targets.Select(item => item.UserId).Order());

            var categoria = await db.CategoriasAvisos.FindAsync(dados.Categoria);
            categoria!.Renomear("Categoria renomeada");
            categoria.DefinirStatus(false);
            var entra = await db.Usuarios.Include(item => item.Departamentos).SingleAsync(item => item.Id == dados.Entra.Id);
            entra.Atualizar(entra.Nome, []);
            await db.SaveChangesAsync(Ct);

            var visivel = await repo.ObterAsync(new(dados.Entra.Id, ContentAccess.Leitor), id, true, Ct);
            Assert.Equal(dados.NomeCategoria, visivel!.Resumo.Categoria);
            Assert.Equal(Agora.AddMinutes(2).UtcDateTime, visivel.Resumo.PublicadoEm);
            Assert.Null(visivel.Edicao);
            Assert.Null(await repo.ObterAsync(new(dados.Excluido.Id, ContentAccess.Leitor), id, true, Ct));

            var recentes = await repo.ListarAsync(new(dados.Fora.Id, ContentAccess.Leitor),
                new(AbaAvisos.Recentes, "comunicado", dados.Categoria, PrioridadeAviso.Urgente, 1), true, Ct);
            Assert.Equal(id, Assert.Single(recentes.Itens).Id);
            Assert.Equal(dados.Categoria, Assert.Single(recentes.Categorias).Id);
            clock.Adiantar(TimeSpan.FromDays(61));
            Assert.Empty((await repo.ListarAsync(new(dados.Fora.Id, ContentAccess.Leitor),
                new(AbaAvisos.Recentes, null, null, null, 1), true, Ct)).Itens);
            Assert.Equal(id, Assert.Single((await repo.ListarAsync(new(dados.Fora.Id, ContentAccess.Leitor),
                new(AbaAvisos.Historico, null, null, null, 1), true, Ct)).Itens).Id);

            db.Remove(categoria);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        }
    }

    [MySqlGmudFact]
    public async Task GestorGerenciaEditorDoSeuDepartamentoERecursoRespeitaAutorizacao()
    {
        var dados = await PrepararAsync();
        var clock = new Relogio();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var gestor = new UsuarioAtual(dados.Gestor.Id, "gestor");
        var admin = new UsuarioAtual(dados.Admin.Id, "admin");
        var gestorFora = new ContentAccess(dados.Fora.Id, ContentAccess.Gestor);
        var leitor = new ContentAccess(dados.Recebe.Id, ContentAccess.Leitor);
        var recursoId = Guid.NewGuid();
        var recurso = new RecursoProtegido(autor.Id, recursoId);
        var departamental = new PublicoAviso(false, [dados.Rede.Id], [dados.Leitor], [], []);
        var geral = departamental with { Geral = true };
        var input = Input(dados.Categoria, departamental) with { RecursoId = recursoId, RecursoTipo = RecursoAviso.Procedimento };

        await using var db = banco.AbrirContexto();
        var repo = Repository(db, autor, clock, recurso);
        var editor = new AvisoHandlers(repo, autor, clock);
        var administrador = new AvisoHandlers(repo, admin, clock);
        Assert.Contains((await editor.Handle(new ObterOpcoesAviso(), Ct)).Pessoas, item => item.Id == dados.Fora.Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            editor.Handle(new SalvarAviso(null, input with { Publico = geral }), Ct));

        var id = (await editor.Handle(new SalvarAviso(null, input), Ct))!.Value;
        var avisoGeral = (await administrador.Handle(new SalvarAviso(null, Input(dados.Categoria, geral)), Ct))!.Value;
        Assert.Null(await repo.ObterAsync(leitor, id, true, Ct));
        Assert.Null(await repo.ObterAsync(gestorFora, id, true, Ct));
        var acessoGestor = ContentAccess.From(gestor);
        Assert.True((await repo.ObterAsync(acessoGestor, id, true, Ct))!.Resumo.PodeGerenciar);
        Assert.False(await repo.PublicarAsync(gestorFora, id, Ct));
        Assert.True(await repo.PublicarAsync(acessoGestor, id, Ct));

        var visto = await repo.ObterAsync(leitor, id, true, Ct);
        Assert.NotNull(visto);
        Assert.Null(visto.RecursoPath);
        Assert.Null(visto.Edicao);
        var paraGestor = (await repo.ObterAsync(acessoGestor, id, true, Ct))!.Edicao!;
        Assert.Null(paraGestor.RecursoId);
        Assert.Equal(id, await repo.SalvarAsync(acessoGestor, id, paraGestor, Ct));
        Assert.Equal(recurso.GetNotificationPath(recursoId),
            (await repo.ObterAsync(ContentAccess.From(autor), id, true, Ct))!.RecursoPath);
        Assert.DoesNotContain(recursoId.ToString(), (await db.Set<OutboxEvent>()
            .SingleAsync(item => item.ResourceId == id, Ct)).Text);
        await Assert.ThrowsAsync<ConflictException>(() => editor.Handle(new SalvarAviso(id,
            input with { Publico = departamental with { Incluidos = [dados.Fora.Id] } }), Ct));

        Assert.True(await repo.FixarAsync(acessoGestor, id, true, Ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.FixarAsync(ContentAccess.From(autor), id, false, Ct));

        Assert.True(await administrador.Handle(new PublicarAviso(avisoGeral), Ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.FixarAsync(acessoGestor, avisoGeral, true, Ct));
        Assert.True(await administrador.Handle(new FixarAviso(avisoGeral, true), Ct));
        clock.Adiantar(TimeSpan.FromDays(61));
        var mural = await repo.ListarAsync(leitor, new(AbaAvisos.Recentes, null, null, null, 1), true, Ct);
        Assert.Contains(mural.Itens, item => item.Id == id && item.Fixado);
        Assert.Contains(mural.Itens, item => item.Id == avisoGeral && item.Fixado);

        var notificacao = new AvisoNotificationAccess(db, new RoleAccess(db, Options.Create(new IdentityOptions())));
        Assert.True(await notificacao.CanReadAsync(leitor.Id, id, Ct));
        Assert.False(await notificacao.CanReadAsync(dados.Fora.Id, id, Ct));
        var rascunho = (await editor.Handle(new SalvarAviso(null, input), Ct))!.Value;
        Assert.True(await repo.ExcluirAsync(acessoGestor, rascunho, Ct));
        Assert.Null(await repo.ObterAsync(ContentAccess.From(autor), rascunho, true, Ct));
    }

    [MySqlGmudFact]
    public async Task AgendamentoSemPublicoAtivoVoltaParaRascunho()
    {
        var dados = await PrepararAsync();
        var clock = new Relogio();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var input = Input(dados.Categoria, new PublicoAviso(false, [], [], [dados.Remove.Id], []))
            with { AgendadoPara = Agora.AddMinutes(1) };
        var id = await SalvarAsync(autor, clock, input);
        await using (var db = banco.AbrirContexto())
        {
            var conta = await db.Users.FindAsync(dados.Remove.Id);
            conta!.EmailConfirmed = false;
            await db.SaveChangesAsync(Ct);
        }

        clock.Adiantar(TimeSpan.FromMinutes(2));
        await using var leitura = banco.AbrirContexto();
        var repo = Repository(leitura, autor, clock);
        await repo.PublicarAgendadoAsync(id, Ct);
        var aviso = await repo.ObterAsync(ContentAccess.From(autor), id, true, Ct);
        Assert.Null(aviso!.Resumo.PublicadoEm);
        Assert.Null(aviso.Resumo.AgendadoPara);
        Assert.NotNull(aviso.Resumo.FalhaAgendamento);
        Assert.False(await leitura.Set<OutboxEvent>().AnyAsync(item => item.ResourceId == id, Ct));
    }

    [MySqlGmudFact]
    public async Task ExcluiRascunhoEAgendadoEPreservaPublicadoNoHistoricoMesmoParaAdmin()
    {
        var dados = await PrepararAsync();
        var clock = new Relogio();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var admin = new UsuarioAtual(dados.Admin.Id, "admin");
        var leitor = new ContentAccess(dados.Recebe.Id, ContentAccess.Leitor);
        var input = Input(dados.Categoria, new PublicoAviso(false, [], [], [leitor.Id], []));
        var rascunho = await SalvarAsync(autor, clock, input);
        var agendado = await SalvarAsync(autor, clock, input with { AgendadoPara = Agora.AddMinutes(1) });
        var publicado = await SalvarAsync(autor, clock, input);

        await using (var db = banco.AbrirContexto())
        {
            var repo = Repository(db, autor, clock);
            var editor = new AvisoHandlers(repo, autor, clock);
            var administrador = new AvisoHandlers(repo, admin, clock);

            Assert.True(await editor.Handle(new ExcluirAviso(rascunho), Ct));
            Assert.True(await administrador.Handle(new ExcluirAviso(agendado), Ct));
            Assert.True(await editor.Handle(new PublicarAviso(publicado), Ct));
            await Assert.ThrowsAsync<ConflictException>(() => editor.Handle(new ExcluirAviso(publicado), Ct));
            await Assert.ThrowsAsync<ConflictException>(() => administrador.Handle(new ExcluirAviso(publicado), Ct));
        }

        clock.Adiantar(TimeSpan.FromMinutes(2));
        await using var leitura = banco.AbrirContexto();
        var publicados = Repository(leitura, autor, clock);
        Assert.False(await leitura.Set<Aviso>().AnyAsync(item => item.Id == rascunho || item.Id == agendado, Ct));
        Assert.DoesNotContain(agendado, await publicados.PendentesAsync(Ct));

        var historico = await publicados.ListarAsync(leitor,
            new(AbaAvisos.Historico, null, dados.Categoria, null, 1), false, Ct);
        Assert.Equal(publicado, Assert.Single(historico.Itens).Id);
        Assert.Equal(leitor.Id, (await leitura.Set<DestinatarioAviso>().SingleAsync(item => item.AvisoId == publicado, Ct)).UsuarioId);
        Assert.True(await new AvisoNotificationAccess(leitura, new RoleAccess(leitura, Options.Create(new IdentityOptions())))
            .CanReadAsync(leitor.Id, publicado, Ct));
        Assert.True(await leitura.Set<OutboxEvent>().AnyAsync(item => item.ResourceId == publicado, Ct));
    }

    [MySqlGmudFact]
    public async Task PreservaVersaoPublicadaPorAgendamentoEAceitaRevisaoSomenteDaVersaoAtual()
    {
        var dados = await PrepararAsync();
        var clock = new Relogio();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var admin = new UsuarioAtual(dados.Admin.Id, "admin");
        var acessoAutor = ContentAccess.From(autor);
        var input = Input(dados.Categoria, new PublicoAviso(false, [], [], [dados.Recebe.Id], []));
        var id = await SalvarAsync(autor, clock, input);
        var revisado = input with
        {
            Titulo = "Título atualizado no rascunho",
            Conteudo = "Texto atualizado no rascunho",
            Prioridade = PrioridadeAviso.Importante,
            AgendadoPara = Agora.AddMinutes(1)
        };
        await using (var db = banco.AbrirContexto())
        {
            var repo = Repository(db, autor, clock);
            Assert.Equal(id, await repo.SalvarAsync(acessoAutor, id, revisado, Ct));
        }

        clock.Adiantar(TimeSpan.FromMinutes(2));
        await using (var db = banco.AbrirContexto())
        {
            var repo = Repository(db, autor, clock);
            await repo.PublicarAgendadoAsync(id, Ct);
        }

        await using var leitura = banco.AbrirContexto();
        var publicado = Repository(leitura, autor, clock);
        var detalhe = (await publicado.ObterAsync(acessoAutor, id, true, Ct))!;
        Assert.NotNull(detalhe.Resumo.PublicadoEm);
        var edicao = detalhe.Edicao!;
        var editor = new AvisoHandlers(publicado, autor, clock);
        var administrador = new AvisoHandlers(publicado, admin, clock);
        await Assert.ThrowsAsync<ConflictException>(() =>
            editor.Handle(new SalvarAviso(id, edicao with { Versao = null, Titulo = "Sem versão de referência" }), Ct));

        var nova = edicao with { Titulo = "Alteração posterior", Conteudo = "Texto revisado", Prioridade = PrioridadeAviso.Normal };
        Assert.Equal(id, await administrador.Handle(new SalvarAviso(id, nova), Ct));
        await Assert.ThrowsAsync<ConflictException>(() =>
            editor.Handle(new SalvarAviso(id, edicao with { Conteudo = "Edição de uma versão desatualizada" }), Ct));

        var final = (await publicado.ObterAsync(acessoAutor, id, true, Ct))!;
        Assert.Equal((nova.Titulo, nova.Conteudo, nova.Prioridade), (final.Resumo.Titulo, final.Conteudo, final.Resumo.Prioridade));
        Assert.Equal(2, final.Resumo.Versao);
        Assert.Equal(detalhe.Resumo.PublicadoEm, final.Resumo.PublicadoEm);

        var original = await leitura.Set<VersaoAviso>().SingleAsync(versao => versao.AvisoId == id && versao.Numero == 1, Ct);
        Assert.Equal((revisado.Titulo, revisado.Conteudo, revisado.Prioridade), (original.Titulo, original.Conteudo, original.Prioridade));
    }

    [MySqlGmudFact]
    public async Task CienciaIdempotentePorVersaoPreservaCoorteEHistoricoIndividual()
    {
        var dados = await PrepararAsync();
        var clock = new Relogio();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var gestor = new UsuarioAtual(dados.Gestor.Id, "gestor");
        var acessoAutor = ContentAccess.From(autor);
        var acessoGestor = ContentAccess.From(gestor);
        var leitor = new ContentAccess(dados.Recebe.Id, ContentAccess.Leitor);
        var segundo = dados.Excluido.Id;
        var externo = new ContentAccess(dados.Fora.Id, ContentAccess.Leitor);
        var input = Input(dados.Categoria, new PublicoAviso(false, [dados.Rede.Id], [dados.Leitor], [], [dados.Remove.Id])) with
        {
            RequerCiencia = true
        };
        var id = await SalvarAsync(autor, clock, input);
        var origem = new OrigemCiencia("192.0.2.2", "Navegador teste");

        await using (var db = banco.AbrirContexto())
        {
            var repo = Repository(db, autor, clock);
            Assert.True(await repo.PublicarAsync(acessoAutor, id, Ct));
            Assert.Equal(id, Assert.Single((await repo.ListarAsync(leitor,
                new(AbaAvisos.Pendentes, null, dados.Categoria, null, 1), false, Ct)).Itens).Id);
            Assert.False(await repo.RegistrarCienciaAsync(externo.Id, id, 1, true, origem, Ct));
            Assert.True(await repo.RegistrarCienciaAsync(leitor.Id, id, 1, false, origem, Ct));
            Assert.True(await repo.RegistrarCienciaAsync(segundo, id, 1, false, origem, Ct));
            var inicial = await repo.IndicadoresAsync(acessoAutor, false, id, 1, 1, Ct);
            Assert.Equal((2, 2, 0, 2), (inicial!.Destinatarios, inicial.Visualizacoes, inicial.Confirmacoes, inicial.Pendentes));
        }

        clock.Adiantar(TimeSpan.FromMinutes(1));
        await using (var primeiro = banco.AbrirContexto())
        await using (var outro = banco.AbrirContexto())
        {
            var resultados = await Task.WhenAll(
                Repository(primeiro, autor, clock).RegistrarCienciaAsync(leitor.Id, id, 1, true, origem, Ct),
                Repository(outro, autor, clock).RegistrarCienciaAsync(leitor.Id, id, 1, true, origem, Ct));
            Assert.All(resultados, resultado => Assert.True(resultado));
        }

        clock.Adiantar(TimeSpan.FromMinutes(1));
        await using (var db = banco.AbrirContexto())
        {
            var repo = Repository(db, autor, clock);
            var pendentes = await repo.ListarAsync(leitor, new(AbaAvisos.Pendentes, null, dados.Categoria, null, 1), false, Ct);
            Assert.Empty(pendentes.Itens);
            var antes = (await repo.ObterAsync(acessoAutor, id, true, Ct))!.Edicao!;
            var perfil = await db.Usuarios.Include(usuario => usuario.Departamentos).SingleAsync(usuario => usuario.Id == leitor.Id, Ct);
            perfil.Atualizar(perfil.Nome, []);
            var novo = await db.Usuarios.Include(usuario => usuario.Departamentos).SingleAsync(usuario => usuario.Id == dados.Fora.Id, Ct);
            novo.Atualizar(novo.Nome, [(await db.Departamentos.FindAsync(dados.Rede.Id))!]);
            var cargo = await db.UserRoles.SingleAsync(item => item.UserId == externo.Id, Ct);
            db.Remove(cargo);
            await db.SaveChangesAsync(Ct);
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = externo.Id, RoleId = dados.Leitor });
            await db.SaveChangesAsync(Ct);

            Assert.Equal(id, await repo.SalvarAsync(acessoAutor, id, antes with { Titulo = "Versão revisada" }, Ct));
            Assert.True(await repo.RegistrarCienciaAsync(leitor.Id, id, 1, true, new(null, "Tentativa posterior"), Ct));
            await Assert.ThrowsAsync<ConflictException>(() => repo.RegistrarCienciaAsync(segundo, id, 1, true, origem, Ct));
            Assert.False(await repo.RegistrarCienciaAsync(externo.Id, id, 2, true, origem, Ct));
            Assert.Null(await repo.ObterAsync(externo, id, false, Ct));

            var atual = await repo.ObterAsync(leitor, id, false, Ct);
            Assert.True(atual!.Resumo.CienciaPendente);
            Assert.Null(await repo.IndicadoresAsync(leitor, true, id, 1, 1, Ct));
            Assert.Null(await repo.HistoricoAsync(leitor, true, id, leitor.Id, Ct));
            Assert.Null(await repo.VersoesAsync(acessoGestor, false, id, Ct));

            var original = (await repo.IndicadoresAsync(acessoGestor, true, id, 1, 1, Ct))!;
            Assert.Equal((2, 2, 1, 1, 100m, 50m), (original.Destinatarios, original.Visualizacoes, original.Confirmacoes,
                original.Pendentes, original.PercentualVisualizado, original.PercentualConfirmado!.Value));
            var revisao = (await repo.IndicadoresAsync(acessoAutor, false, id, 2, 1, Ct))!;
            Assert.Equal((2, 0, 0, 2), (revisao.Destinatarios, revisao.Visualizacoes, revisao.Confirmacoes, revisao.Pendentes));
            var coorte = new[] { leitor.Id, segundo }.Order().ToArray();
            Assert.Equal(coorte, revisao.Pessoas.Select(pessoa => pessoa.UsuarioId).Order());

            var evento = await db.Set<OutboxEvent>().Include(item => item.Targets)
                .SingleAsync(item => item.ResourceId == id && item.ResourceKind == AvisoRevisaoNotificationAccess.Revisao, Ct);
            Assert.True(evento.ExplicitAudience);
            Assert.True(evento.Internal);
            Assert.False(evento.Email);
            Assert.Equal(coorte, evento.Targets.Select(dest => dest.UserId).Order());
            Assert.Equal("Aviso atualizado no mural", evento.Subject);
            Assert.Equal("Acesse o mural para ler a nova versão do comunicado.", evento.Text);

            var roles = new RoleAccess(db, Options.Create(new IdentityOptions()));
            var acessoRevisao = new AvisoRevisaoNotificationAccess(db, roles);
            var store = new CommunicationStore(db, autor, [acessoRevisao, new AvisoNotificationAccess(db, roles)]);
            var entregas = await store.Recipients(store.Events(evento.Id), CommunicationChannel.Internal)
                .Select(item => item.Id).ToArrayAsync(Ct);
            Assert.Equal(coorte, entregas.Order());
            Assert.True(await store.CanReadAsync(evento, leitor.Id, Ct));
            Assert.False(await store.CanReadAsync(evento, externo.Id, Ct));
            Assert.False(await store.CanReadAsync(evento, dados.Admin.Id, Ct));

            var historico = (await repo.HistoricoAsync(acessoAutor, false, id, leitor.Id, Ct))!.Versoes;
            Assert.Null(historico.Single(v => v.Versao == 2).ConfirmadaEm);
            Assert.Equal(Agora.AddMinutes(1).UtcDateTime, historico.Single(v => v.Versao == 1).ConfirmadaEm);
            var registro = await db.Set<CienciaAviso>().AsNoTracking()
                .SingleAsync(item => item.AvisoId == id && item.UsuarioId == leitor.Id, Ct);
            Assert.Equal(origem.UserAgent, registro.ConfirmacaoUserAgent);
            Assert.Equal(origem.Ip, registro.VisualizacaoIp);

            clock.Adiantar(TimeSpan.FromDays(91));
            Assert.Equal(id, Assert.Single((await repo.ListarAsync(leitor,
                new(AbaAvisos.Pendentes, null, dados.Categoria, null, 1), false, Ct)).Itens).Id);
            await repo.LimparMetadadosCienciaAsync(Ct);
            registro = await db.Set<CienciaAviso>().AsNoTracking()
                .SingleAsync(item => item.AvisoId == id && item.UsuarioId == leitor.Id, Ct);
            Assert.Null(registro.ConfirmacaoUserAgent);
            Assert.Null(registro.VisualizacaoIp);
            Assert.NotNull(registro.ConfirmadaEm);
            Assert.NotNull(registro.VisualizadaEm);

            var conta = await db.Users.FindAsync(leitor.Id);
            conta!.EmailConfirmed = false;
            await db.SaveChangesAsync(Ct);
            Assert.False(await store.CanDeliverAsync(evento, leitor.Id, CommunicationChannel.Internal, Ct));
            Assert.False(await store.CanReadAsync(evento, leitor.Id, Ct));
        }
    }

    [MySqlGmudFact]
    public async Task RevisoesConcorrentesGravamApenasUmaVersaoEUmEvento()
    {
        var dados = await PrepararAsync();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var acesso = ContentAccess.From(autor);
        var clock = new Relogio();
        var input = Input(dados.Categoria, new PublicoAviso(false, [], [], [dados.Recebe.Id], []));
        var id = await SalvarAsync(autor, clock, input);

        await using (var db = banco.AbrirContexto())
            Assert.True(await Repository(db, autor, clock).PublicarAsync(acesso, id, Ct));

        var revisao = input with { Versao = 1, Prioridade = PrioridadeAviso.Importante };
        await using var primeiro = banco.AbrirContexto();
        await using var segundo = banco.AbrirContexto();
        var resultados = await Task.WhenAll(TentarRevisarAsync(primeiro), TentarRevisarAsync(segundo));
        Assert.Single(resultados, salvo => salvo);
        Assert.Single(resultados, salvo => !salvo);

        await using var leitura = banco.AbrirContexto();
        var versoes = await leitura.Set<VersaoAviso>().Where(item => item.AvisoId == id)
            .OrderBy(item => item.Numero).Select(item => item.Numero).ToArrayAsync(Ct);
        Assert.Equal(new[] { 1, 2 }, versoes);
        var evento = await leitura.Set<OutboxEvent>().Include(item => item.Targets)
            .SingleAsync(item => item.ResourceId == id && item.ResourceKind == AvisoRevisaoNotificationAccess.Revisao, Ct);
        Assert.Equal(dados.Recebe.Id, Assert.Single(evento.Targets).UserId);

        async Task<bool> TentarRevisarAsync(RapidWikiDbContext db)
        {
            try
            {
                return await Repository(db, autor, clock).SalvarAsync(acesso, id, revisao, Ct) == id;
            }
            catch (ConflictException)
            {
                return false;
            }
        }
    }

    [MySqlGmudFact]
    public async Task SalvarSemMudancaOuAlterarApenasRecursoNaoNotificaRevisao()
    {
        var dados = await PrepararAsync();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var acesso = ContentAccess.From(autor);
        var clock = new Relogio();
        var input = Input(dados.Categoria, new PublicoAviso(false, [], [], [dados.Recebe.Id], []));
        var id = await SalvarAsync(autor, clock, input);
        var recursoId = Guid.NewGuid();

        await using var db = banco.AbrirContexto();
        var repo = Repository(db, autor, clock, new RecursoProtegido(autor.Id, recursoId));
        Assert.True(await repo.PublicarAsync(acesso, id, Ct));
        Assert.Equal(id, await repo.SalvarAsync(acesso, id, input with { Versao = 1 }, Ct));
        Assert.Equal(id, await repo.SalvarAsync(acesso, id,
            input with { Versao = 1, RecursoTipo = RecursoAviso.Procedimento, RecursoId = recursoId }, Ct));

        var aviso = (await repo.ObterAsync(acesso, id, true, Ct))!;
        Assert.Equal(1, aviso.Resumo.Versao);
        Assert.Equal(recursoId, aviso.Edicao!.RecursoId);
        var eventos = await db.Set<OutboxEvent>().Where(item => item.ResourceId == id).ToArrayAsync(Ct);
        Assert.Equal(AvisoNotificationAccess.Kind, Assert.Single(eventos).ResourceKind);
    }

    [MySqlGmudFact]
    public async Task ManualSemCienciaRegistraVisualizacaoSemExigirConfirmacao()
    {
        var dados = await PrepararAsync();
        var autor = new UsuarioAtual(dados.Editor.Id, "editor");
        var clock = new Relogio();
        var acessoAutor = ContentAccess.From(autor);
        var id = await SalvarAsync(autor, clock,
            Input(dados.Categoria, new PublicoAviso(false, [], [], [dados.Recebe.Id], [])));
        await using var db = banco.AbrirContexto();
        var repo = Repository(db, autor, clock);
        await repo.PublicarAsync(acessoAutor, id, Ct);
        Assert.True(await repo.RegistrarCienciaAsync(dados.Recebe.Id, id, 1, false, new(null, null), Ct));
        await Assert.ThrowsAsync<ConflictException>(() =>
            repo.RegistrarCienciaAsync(dados.Recebe.Id, id, 1, true, new(null, null), Ct));
        var indicadores = (await repo.IndicadoresAsync(acessoAutor, false, id, 1, 1, Ct))!;
        Assert.Equal(1, indicadores.Visualizacoes);
        Assert.Equal(0, indicadores.Pendentes);
        Assert.Null(indicadores.PercentualConfirmado);
        Assert.False(indicadores.RequerCiencia);
        var automatico = new Aviso { Automatico = true };
        automatico.Publicar(Agora.UtcDateTime, "Categoria", [dados.Recebe.Id]);
        Assert.True(Assert.Single(automatico.Versoes).RequerCiencia);
    }

    private async Task<Guid> SalvarAsync(UsuarioAtual autor, Relogio clock, AvisoInput input)
    {
        await using var db = banco.AbrirContexto();
        return (await new AvisoHandlers(Repository(db, autor, clock), autor, clock)
            .Handle(new SalvarAviso(null, input), Ct))!.Value;
    }

    private static AvisoRepository Repository(RapidWikiDbContext db, UsuarioAtual autor, Relogio clock,
        params ICommunicationResourceAccess[] politicas) =>
        new(db, new CommunicationStore(db, autor, politicas), politicas, clock);

    private static AvisoInput Input(Guid categoria, PublicoAviso publico) =>
        new("Comunicado de teste", "Conteúdo do comunicado", categoria, PrioridadeAviso.Urgente, publico, null, null, null);

    private async Task<Cenario> PrepararAsync()
    {
        await using var db = banco.AbrirContexto();
        var sufixo = Guid.NewGuid().ToString("N");
        var rede = new Departamento($"Rede {sufixo}");
        var campo = new Departamento($"Campo {sufixo}");
        var categoria = new CategoriaAviso($"Categoria de teste {sufixo}");
        db.AddRange(rede, campo, categoria);
        var leitor = Cargo("Leitor");
        var outro = Cargo("Outro");
        var editor = Conta("Editor", Cargo("Editor"), rede);
        var gestor = Conta("Gestor", Cargo("Gestor"), rede);
        var roleAdmin = await db.Roles.SingleOrDefaultAsync(item => item.NormalizedName == "ADMIN", Ct);
        var admin = Conta("Admin", roleAdmin?.Id ?? Cargo("Admin", nativo: true));
        var recebe = Conta("Recebe", leitor, rede);
        var entra = Conta("Entra", outro);
        var fora = Conta("Fora", outro);
        var excluido = Conta("Excluído", leitor, rede);
        var remove = Conta("Remove", leitor, rede);
        await db.SaveChangesAsync(Ct);
        return new(rede, campo, categoria.Id, categoria.Nome, leitor, outro, editor, gestor, admin, recebe, entra, fora, excluido, remove);

        Guid Cargo(string nome, bool nativo = false)
        {
            var role = new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = nome,
                NormalizedName = nativo ? "ADMIN" : $"{nome.ToUpperInvariant()}-{sufixo}" };
            db.Roles.Add(role);
            db.RoleClaims.Add(new IdentityRoleClaim<Guid>
            {
                RoleId = role.Id, ClaimType = Permissions.Claim, ClaimValue = Permissions.Comunicacao.ConsultarAvisos
            });
            return role.Id;
        }

        Usuario Conta(string nome, Guid role, params Departamento[] departamentos)
        {
            var id = Guid.NewGuid();
            var usuario = new Usuario(id, nome);
            usuario.Atualizar(nome, departamentos);
            db.Usuarios.Add(usuario);
            db.Users.Add(new IdentityUser<Guid> { Id = id, EmailConfirmed = true, Email = $"{id}@example.test" });
            db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = id, RoleId = role });
            return usuario;
        }
    }

    private sealed record Cenario(Departamento Rede, Departamento Campo, Guid Categoria, string NomeCategoria,
        Guid Leitor, Guid OutroCargo, Usuario Editor, Usuario Gestor, Usuario Admin, Usuario Recebe,
        Usuario Entra, Usuario Fora, Usuario Excluido, Usuario Remove);

    private sealed class Relogio : TimeProvider
    {
        private DateTimeOffset _agora = Agora;
        public void Adiantar(TimeSpan intervalo) => _agora += intervalo;
        public override DateTimeOffset GetUtcNow() => _agora;
    }

    private sealed record UsuarioAtual(Guid Id, string Nivel) : ICurrentUser
    {
        public string Role => Nivel == "admin" ? Roles.Admin : Roles.Editor;
        public bool IsInRole(string role) => Role == role;
        public bool HasPermission(string permission) => Permissions.Padrao(Nivel).Contains(permission);
    }

    private sealed class RecursoProtegido(Guid autor, Guid id) : ICommunicationResourceAccess
    {
        public string ResourceKind => ProcedimentoComunicacao.Publicacao;
        public Task<bool> CanReadAsync(Guid userId, Guid resourceId, CancellationToken cancellationToken) =>
            Task.FromResult(userId == autor && resourceId == id);
        public string GetNotificationPath(Guid resourceId) => $"/procedures/{resourceId}";
    }
}
