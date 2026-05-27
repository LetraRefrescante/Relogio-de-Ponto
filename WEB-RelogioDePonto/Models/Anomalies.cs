using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Models
{
    public enum AnomalyType
    {
        // 1. AUSÊNCIAS ABONADAS (O colaborador não trabalha, mas o saldo do dia fica a ZERO - não deve horas)
        GozoDeFerias,
        Casamento,
        Luto,
        Nascimento,
        Gravidez,
        BaixaMedica,
        BaixaDeSeguro,
        Sindical,
        FaltaJustificada,

        // 2. AUSÊNCIAS PENALIZADAS (O colaborador faltou e o saldo do dia fica a -8h no banco de horas)
        FaltaInjustificada,
        FaltasDeGreve,
        SuspensaoPorCastigo,

        // 3. COMPENSAÇÃO DE HORAS (O colaborador fica em casa a gastar horas que tinha acumuladas)
        GozoHoraExtra,

        // 4. MULTIPLICADORES DE HORA EXTRA (Se ele trabalhar neste dia, as horas valem mais)
        HoraExtra100,
        HoraExtra150,
        HoraExtra200,
        ExtraVariavel,

        // 5. ERROS DE SISTEMA (Detetados automaticamente)
        FaltaDePicagemSaida,
        PausaExcessiva,
        EntradaTardia,
        SaidaAntecipada,

        // 6. TESTES / ESPECIAIS
        Ficticia
    }
    public class Anomalies
    {
        public int Id { get; set; }
        public int OrganizationId { get; set; }
        public int? EmployeeId { get; set; }
        public Employee? Employee { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }
        public decimal Quantity { get; set; }

        [Required]
        public AnomalyType Type { get; set; }

        [StringLength(150)]
        public string Description { get; set; } = string.Empty;

        public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
    }
}
