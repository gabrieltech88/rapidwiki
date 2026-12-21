using RapidWiki.Application.Atividades;
using RapidWiki.Application.Common.Authorization;
using MediatR;
using RapidWiki.Application.Interfaces;
using RapidWiki.Domain.Enums;
using RapidWiki.Domain.Entities;

namespace RapidWiki.Application.DeleteRascunho;

public class DeleteRascunhoHandler : IRequestHandler<DeleteRascunhoRequest, Guid>
{
    private readonly ICurrentUser _currentUser;
    private readonly IProcedimentoRepository _procedimentoRepository;
    private readonly IProcedimentoRascunhoRepository _procedimentoRascunhoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAtividadesConteudo _atividades;

    public DeleteRascunhoHandler(ICurrentUser currentUser, IProcedimentoRepository procedimentoRepository, IProcedimentoRascunhoRepository procedimentoRascunhoRepository, IUnitOfWork unitOfWork, IAtividadesConteudo atividades)
    {
        _currentUser = currentUser;
        _procedimentoRepository = procedimentoRepository;
        _procedimentoRascunhoRepository = procedimentoRascunhoRepository;
        _unitOfWork = unitOfWork;
        _atividades = atividades;
    }

    public async Task<Guid> Handle(DeleteRascunhoRequest request, CancellationToken cancellationToken)
    {
        var acesso = ContentAccess.From(_currentUser);

        if (!acesso.PodeEditar)
        {
            throw new UnauthorizedAccessException("Você não possui permissão para excluir rascunhos.");
        }

        var revisao = await _procedimentoRascunhoRepository.GetByProcedimentoIdByUserAsync(request.Id, acesso, cancellationToken);

        if (revisao is not null)
        {
            if (!acesso.PodeEditarConteudo(revisao.Procedimento))
                throw new KeyNotFoundException("Rascunho não encontrado.");
            revisao.Procedimento.RegistrarAlteracaoDeRevisao();
            await _atividades.RegistrarAsync(ContextoAtividade.De(revisao.Procedimento, revisao),
                acesso.Id, AcaoAtividade.DescarteRevisao, cancellationToken);
            _procedimentoRascunhoRepository.Delete(revisao);
            await _unitOfWork.SaveChangesAsync();

            return request.Id;
        }

        var procedimento = await _procedimentoRepository.GetByIdForUpdateAsync(request.Id, acesso, cancellationToken);

        if (procedimento is null || !acesso.PodeEditarConteudo(procedimento) || procedimento.Status != StatusProcedimento.Rascunho)
        {
            throw new KeyNotFoundException("Rascunho não encontrado.");
        }

        await _atividades.RegistrarAsync(ContextoAtividade.De(procedimento), acesso.Id,
            AcaoAtividade.DescarteRevisao, cancellationToken);
        await _procedimentoRepository.DeleteAsync(procedimento.Id);
        await _unitOfWork.SaveChangesAsync();

        return request.Id;
    }
}
