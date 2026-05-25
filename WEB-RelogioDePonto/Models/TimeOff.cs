using System;
using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Models
{
    public enum TimeOffType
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

        // 5. TESTES / ESPECIAIS
        Ficticia
    }

    public class TimeOff
    {
        public int Id { get; set; }
        public int? EmployeeId { get; set; } // NULL se for Feriado Geral, ID se for específico do funcionário

        [Required]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }

        [Required]
        public TimeOffType Type { get; set; }

        [StringLength(150)]
        public string Description { get; set; } = string.Empty;
    }
}