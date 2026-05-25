namespace WEB_RelogioDePonto.Views.ViewModels
{
    public class TimeBankRowViewModel
    {
        public string Codigo { get; set; } = string.Empty;
        public string Nome { get; set; } = string.Empty;
        public string Local { get; set; } = string.Empty;
        public string SaldoHoras { get; set; } = string.Empty;
        public bool IsNegative { get; set; }
        public string TotalHorasTrabalhadas { get; set; } = string.Empty;
    }
}