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

    public CreateProcedimentoHandler(ICurrentUser currentUser, IImagemProcedimento imagens, IProcedimentoRepository procedimentoRepository, IUnitOfWork unitOfWork, IMapper mapper, IDepartamentoRepository departamentoRepository)
    {
        _procedimentoRepository = procedimentoRepository;
        _mapper = mapper;
        _departamentoRepository = departamentoRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _imagens = imagens;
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

        await _unitOfWork.SaveChangesAsync();

        return result.Id;
    }
}