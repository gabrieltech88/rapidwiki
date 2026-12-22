namespace RapidWiki.Domain.Entities;

public interface IConteudoDepartamental
{
    Guid AutorId { get; }
    int NivelAutor { get; }
    int NivelMinimo { get; set; }
    int NivelRestricao { get; set; }
    Guid? RestritoPorId { get; set; }
    ICollection<Departamento> Departamentos { get; }
}
