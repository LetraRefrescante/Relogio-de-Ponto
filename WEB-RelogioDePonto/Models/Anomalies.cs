using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Models
{
    public enum AnomalyType
    {
        // 1. AUSÊNCIAS ABONADAS (O colaborador não trabalha, mas o saldo do dia fica a ZERO - não deve horas)
        [Display(Name = "Gozo de Férias")]
        GozoDeFerias,
        [Display(Name = "Casamento")]
        Casamento,
        [Display(Name = "Luto")]
        Luto,
        [Display(Name = "Nascimento")]
        Nascimento,
        [Display(Name = "Gravidez")]
        Gravidez,
        [Display(Name = "Baixa Médica")]
        BaixaMedica,
        [Display(Name = "Baixa de Seguro")]
        BaixaDeSeguro,
        [Display(Name = "Sindical")]
        Sindical,
        [Display(Name = "Falta Justificada")]
        FaltaJustificada,

        // 2. AUSÊNCIAS PENALIZADAS (O colaborador faltou e o saldo do dia fica a -8h no banco de horas)
        [Display(Name = "Falta Injustificada")]
        FaltaInjustificada,
        [Display(Name = "Faltas de Greve")]
        FaltasDeGreve,
        [Display(Name = "Suspensão por Castigo")]
        SuspensaoPorCastigo,

        // 3. COMPENSAÇÃO DE HORAS (O colaborador fica em casa a gastar horas que tinha acumuladas)
        [Display(Name = "Gozo de Hora Extra")]
        GozoHoraExtra,

        // 4. MULTIPLICADORES DE HORA EXTRA (Se ele trabalhar neste dia, as horas valem mais)
        [Display(Name = "Hora Extra 100%")]
        HoraExtra100,
        [Display(Name = "Hora Extra 150%")]
        HoraExtra150,
        [Display(Name = "Hora Extra 200%")]
        HoraExtra200,
        [Display(Name = "Extra Variável")]
        ExtraVariavel,

        // 5. ERROS DE SISTEMA (Detetados automaticamente)
        [Display(Name = "Falta de Picagem de Saída")]
        FaltaDePicagemSaida,
        [Display(Name = "Pausa Excessiva")]
        PausaExcessiva,
        [Display(Name = "Entrada Tardia")]
        EntradaTardia,
        [Display(Name = "Saída Antecipada")]
        SaidaAntecipada,

        // 6. TESTES / ESPECIAIS
        [Display(Name = "Fictícia")]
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
