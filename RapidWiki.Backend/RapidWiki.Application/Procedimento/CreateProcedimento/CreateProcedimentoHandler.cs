using RapidWiki.Application.Atividades;
using RapidWiki.Application.Versoes;
using RapidWiki.Domain.Enums;
using RapidWiki.Application.Avisos;
using RapidWiki.Application.Common.Authorization;
using AutoMapper;
using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.CreateProcedimento;

public class CreateProcedimentoHandler : IRequestHandler<CreateProcedimentoRequest, Guid>
{
    private readonly IProcedimentoRepository _procedimentoRepository;
    private readonly IDepartamentoRepository _departamentoRepository;
    private readonly IMapper _mapper;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IImagemProcedimento _imagens;
    private readonly IAvisoAutomatico _avisos;
    private readonly IVersoesPublicadas _versoes;
    private readonly IAtividadesConteudo _atividades;

    public CreateProcedimentoHandler(ICurrentUser currentUser, IImagemProcedimento imagens, IAvisoAutomatico avisos,
        IVersoesPublicadas versoes, IAtividadesConteudo atividades, IProcedimentoRepository procedimentoRepository,
        IUnitOfWork unitOfWork, IMapper mapper, IDepartamentoRepository departamentoRepository)
    {
        _procedimentoRepository = procedimentoRepository;
        _mapper = mapper;
        _departamentoRepository = departamentoRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _imagens = imagens;
        _avisos = avisos;
        _versoes = versoes;
        _atividades = atividades;
    }

    public async Task<Guid> Handle(CreateProcedimentoRequest request, CancellationToken cancellationToken)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var departamentosIds = request.DepartamentosIds.Distinct().ToList();

        if (departamentosIds.Count == 0)
        {
            throw new ArgumentException("Selecione pelo menos um departamento.");
        }

        var acesso = ContentAccess.From(_currentUser);
        if (request.Status is not (StatusProcedimento.Rascunho or StatusProcedimento.Publicado))
            throw new ArgumentException("Status do procedimento inválido.");
        if (request.Status == StatusProcedimento.Publicado && !acesso.Global)
            throw new UnauthorizedAccessException("Publique a versão aprovada pelo fluxo de revisão.");
        if (!acesso.PodeEditar || !acesso.PodeAlterarDepartamentos(acesso.Global ? null :
            (await _departamentoRepository.GetByUserAsync(acesso.Id, false, cancellationToken))
                .Select(d => d.Id).ToHashSet(), [], departamentosIds))
            throw new UnauthorizedAccessException("Você não possui acesso aos departamentos informados.");

        var procedimento = _mapper.Map<Procedimento>(request);

        procedimento.AutorId = acesso.Id;
        procedimento.NivelAutor = acesso.Nivel;
        acesso.AlterarVisibilidade(procedimento, request.NivelMinimo);

        foreach (var departamentoId in departamentosIds)
        {
            var departamento = await _departamentoRepository.GetByIdAsync(departamentoId);

            if (departamento is null)
            {
                throw new KeyNotFoundException($"Departamento {departamentoId} não encontrado.");
            }

            procedimento.Departamentos.Add(departamento);
        }

        await _imagens.VincularAsync(procedimento.Id, procedimento.Conteudo, null, null, cancellationToken);
        var result = await _procedimentoRepository.CreateAsync(procedimento);

        var publicado = procedimento.Status == StatusProcedimento.Publicado;
        if (publicado)
            procedimento.RegistrarPublicacao();

        var contexto = ContextoAtividade.De(procedimento);
        await _atividades.RegistrarAsync(contexto, acesso.Id, AcaoAtividade.Criacao, cancellationToken,
            exigeEdicao: !publicado);
        if (publicado)
        {
            await _atividades.RegistrarAsync(contexto, acesso.Id, AcaoAtividade.Publicacao, cancellationToken,
                exigeEdicao: false);
            await _versoes.RegistrarAsync(new(procedimento, acesso.Id, procedimento.AtualizadoEm), cancellationToken);
            await _avisos.RegistrarAsync(RecursoAviso.Procedimento, procedimento.Id, procedimento, acesso,
                revisao: false, cancellationToken);
        }
        await _unitOfWork.SaveChangesAsync();

        return result.Id;
    }
}