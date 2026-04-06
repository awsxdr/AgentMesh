namespace AgentMesh.Core;

public class Image(byte[] imageData)
{
    private static readonly HttpClient HttpClient = new();

    public static async Task<Image> FromFile(string filePath) =>
        new(await File.ReadAllBytesAsync(filePath));

    public static async Task<Image> FromUrl(Uri uri)
    {
        var response = await HttpClient.GetAsync(uri);
        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadAsByteArrayAsync();

        if (data == null)
            throw new Exception();

        return new(data);
    }

    public static Image FromBase64String(string base64String) =>
        new(Convert.FromBase64String(base64String));

    public override string ToString() =>
        Convert.ToBase64String(imageData);
}
