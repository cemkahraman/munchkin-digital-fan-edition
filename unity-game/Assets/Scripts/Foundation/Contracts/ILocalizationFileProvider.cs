namespace Munchkin.Foundation.Contracts
{
    public interface ILocalizationFileProvider
    {
        byte[] ReadAllBytes(string relativePath);
    }
}
