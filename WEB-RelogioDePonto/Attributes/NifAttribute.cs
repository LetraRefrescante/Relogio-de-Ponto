using System.ComponentModel.DataAnnotations;

namespace WEB_RelogioDePonto.Attributes
{
    public class NifAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            string nif = value?.ToString() ?? "";

            // 1. Tem de ter 9 dígitos e ser numérico
            if (nif.Length != 9 || !long.TryParse(nif, out _))
                return new ValidationResult("O NIF deve ter 9 dígitos numéricos.");

            // 2. Primeiro dígito deve ser válido
            int firstDigit = int.Parse(nif[0].ToString());
            int[] validFirstDigits = { 1, 2, 3, 5, 6, 8, 9 };
            if (!validFirstDigits.Contains(firstDigit))
                return new ValidationResult("NIF inválido (prefixo desconhecido).");

            // 3. Algoritmo de validação (Modulo 11)
            int checkDigit = int.Parse(nif[8].ToString());
            int sum = 0;
            for (int i = 0; i < 8; i++)
            {
                sum += int.Parse(nif[i].ToString()) * (9 - i);
            }

            int res = sum % 11;
            int calculatedDigit = (res == 0 || res == 1) ? 0 : 11 - res;

            if (checkDigit != calculatedDigit)
                return new ValidationResult("O NIF introduzido não é matematicamente válido.");

            return ValidationResult.Success;
        }
    }
}