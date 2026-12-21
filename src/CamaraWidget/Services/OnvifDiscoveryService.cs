using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace CamaraWidget.Services;

public sealed record OnvifDevice(string Address, string XAddr);

public sealed class OnvifDiscoveryService
{
    public async Task<IReadOnlyList<OnvifDevice>> DiscoverAsync(TimeSpan timeout, CancellationToken token = default)
    {
        const string probe = "<?xml version=\"1.0\" encoding=\"UTF-8\"?><e:Envelope xmlns:e=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:w=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\"><e:Header><w:MessageID>uuid:CAMARAWIDGET-ID</w:MessageID><w:To>urn:schemas-xmlsoap-org:ws:2005:04:discovery</w:To><w:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</w:Action></e:Header><e:Body><d:Probe><d:Types>dn:NetworkVideoTransmitter</d:Types></d:Probe></e:Body></e:Envelope>";
        var payload = Encoding.UTF8.GetBytes(probe.Replace("CAMARAWIDGET-ID", Guid.NewGuid().ToString()));
        using var udp = new UdpClient(AddressFamily.InterNetwork); udp.Client.ReceiveTimeout = 500;
        await udp.SendAsync(payload, payload.Length, new IPEndPoint(IPAddress.Parse("239.255.255.250"), 3702));
        var found = new Dictionary<string, OnvifDevice>(StringComparer.OrdinalIgnoreCase);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token); linked.CancelAfter(timeout);
        while (!linked.IsCancellationRequested)
        {
            try
            {
                var result = await udp.ReceiveAsync(linked.Token);
                string xml = Encoding.UTF8.GetString(result.Buffer);
                foreach (Match m in Regex.Matches(xml, @"<(?:\w+:)?XAddrs[^>]*>(.*?)</(?:\w+:)?XAddrs>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
                    foreach (string x in WebUtility.HtmlDecode(m.Groups[1].Value).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                        if (Uri.TryCreate(x, UriKind.Absolute, out var uri)) found[x] = new(result.RemoteEndPoint.Address.ToString(), uri.ToString());
            }
            catch (OperationCanceledException) { break; }
            catch (SocketException) { if (linked.IsCancellationRequested) break; }
        }
        return found.Values.ToList();
    }
}
