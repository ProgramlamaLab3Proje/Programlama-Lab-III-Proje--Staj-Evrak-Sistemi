namespace StajEvrakSistemi.Validators;

//bütün validatorların türediği soyut sınıf
public abstract class BaseValidator
{
    public abstract ValidationResult Validate(string input);
}