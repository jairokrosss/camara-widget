using System.Net.Http;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using CamaraWidget.Models;

namespace CamaraWidget.Services;

public sealed class OnvifPtzService
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };

    public async Task EnsureReadyAsync(CameraConfig camera)
    {
        if (!string.IsNullOrWhiteSpace(camera.OnvifPtzService) && !string.IsNullOrWhiteSpace(camera.OnvifProfileToken)) return;
        var stream = new Uri(camera.Url); var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(camera.OnvifDeviceService)) candidates.Add(camera.OnvifDeviceService);
        candidates.Add($"http://{stream.Host}/onvif/device_service");
        candidates.Add($"http://{stream.Host}:8899/onvif/device_service");
        Exception? last = null;
        foreach (string endpoint in candidates.Distinct())
        {
            try
            {
                string response = await SendAsync(endpoint, "http://www.onvif.org/ver10/device/wsdl/GetCapabilities", "<tds:GetCapabilities><tds:Category>All</tds:Category></tds:GetCapabilities>", camera);
                var doc = XDocument.Parse(response);
                string media = FindCapability(doc, "Media"); string ptz = FindCapability(doc, "PTZ");
                if (string.IsNullOrWhiteSpace(media) || string.IsNullOrWhiteSpace(ptz)) throw new InvalidOperationException("La cámara no informó servicios Media/PTZ.");
                string profiles = await SendAsync(media, "http://www.onvif.org/ver10/media/wsdl/GetProfiles", "<trt:GetProfiles/>", camera);
                var profilesDoc = XDocument.Parse(profiles);
                var profile = profilesDoc.Descendants().FirstOrDefault(x => x.Name.LocalName == "Profiles" && x.Descendants().Any(d => d.Name.LocalName == "PTZConfiguration")) ?? profilesDoc.Descendants().FirstOrDefault(x => x.Name.LocalName == "Profiles");
                string token = profile?.Attributes().FirstOrDefault(a => a.Name.LocalName == "token")?.Value ?? "";
                if (string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("No se encontró un perfil ONVIF utilizable.");
                camera.OnvifDeviceService = endpoint; camera.OnvifMediaService = media; camera.OnvifPtzService = ptz; camera.OnvifProfileToken = token; return;
            }
            catch (Exception ex) { last = ex; }
        }
        throw new InvalidOperationException("No se pudo conectar al control PTZ ONVIF. Verificá que PTZ/ONVIF esté habilitado en la cámara.", last);
    }

    public async Task MoveAsync(CameraConfig camera, double x, double y, double zoom)
    {
        await EnsureReadyAsync(camera);
        string token = Escape(camera.OnvifProfileToken);
        string velocity = $"<tt:PanTilt x=\"{x.ToString(System.Globalization.CultureInfo.InvariantCulture)}\" y=\"{y.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"/><tt:Zoom x=\"{zoom.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"/>";
        await SendAsync(camera.OnvifPtzService, "http://www.onvif.org/ver20/ptz/wsdl/ContinuousMove", $"<tptz:ContinuousMove><tptz:ProfileToken>{token}</tptz:ProfileToken><tptz:Velocity>{velocity}</tptz:Velocity></tptz:ContinuousMove>", camera);
    }

    public async Task StopAsync(CameraConfig camera)
    {
        if (string.IsNullOrWhiteSpace(camera.OnvifPtzService) || string.IsNullOrWhiteSpace(camera.OnvifProfileToken)) return;
        string token = Escape(camera.OnvifProfileToken);
        await SendAsync(camera.OnvifPtzService, "http://www.onvif.org/ver20/ptz/wsdl/Stop", $"<tptz:Stop><tptz:ProfileToken>{token}</tptz:ProfileToken><tptz:PanTilt>true</tptz:PanTilt><tptz:Zoom>true</tptz:Zoom></tptz:Stop>", camera);
    }

    private async Task<string> SendAsync(string endpoint, string action, string body, CameraConfig camera)
    {
        string security = SecurityHeader(camera.User, camera.Password);
        string envelope = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:tds=\"http://www.onvif.org/ver10/device/wsdl\" xmlns:trt=\"http://www.onvif.org/ver10/media/wsdl\" xmlns:tptz=\"http://www.onvif.org/ver20/ptz/wsdl\" xmlns:tt=\"http://www.onvif.org/ver10/schema\"><s:Header>{security}</s:Header><s:Body>{body}</s:Body></s:Envelope>";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new StringContent(envelope, Encoding.UTF8, "application/soap+xml") };
        request.Content.Headers.ContentType!.Parameters.Add(new System.Net.Http.Headers.NameValueHeaderValue("action", $"\"{action}\""));
        using var response = await _http.SendAsync(request); string result = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode || result.Contains(":Fault", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"ONVIF respondió {(int)response.StatusCode}.");
        return result;
    }

    private static string FindCapability(XDocument doc, string capability)
    {
        var node = doc.Descendants().FirstOrDefault(x => x.Name.LocalName == capability);
        return node?.Descendants().FirstOrDefault(x => x.Name.LocalName == "XAddr")?.Value ?? "";
    }

    private static string SecurityHeader(string user, string password)
    {
        if (string.IsNullOrWhiteSpace(user)) return "";
        byte[] nonce = RandomNumberGenerator.GetBytes(16); string created = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
        byte[] createdBytes = Encoding.UTF8.GetBytes(created), passwordBytes = Encoding.UTF8.GetBytes(password ?? "");
        byte[] combined = new byte[nonce.Length + createdBytes.Length + passwordBytes.Length]; Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length); Buffer.BlockCopy(createdBytes, 0, combined, nonce.Length, createdBytes.Length); Buffer.BlockCopy(passwordBytes, 0, combined, nonce.Length + createdBytes.Length, passwordBytes.Length);
        string digest = Convert.ToBase64String(SHA1.HashData(combined));
        return $"<wsse:Security s:mustUnderstand=\"1\" xmlns:wsse=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd\" xmlns:wsu=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd\"><wsse:UsernameToken><wsse:Username>{Escape(user)}</wsse:Username><wsse:Password Type=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest\">{digest}</wsse:Password><wsse:Nonce EncodingType=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary\">{Convert.ToBase64String(nonce)}</wsse:Nonce><wsu:Created>{created}</wsu:Created></wsse:UsernameToken></wsse:Security>";
    }
    private static string Escape(string value) => SecurityElement.Escape(value) ?? "";
}
