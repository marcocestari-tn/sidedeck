using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace SideDeck.Service;

/// <summary>
/// Apre e chiude l'accesso dalla rete locale. "Aperto" significa due cose insieme:
/// una regola nel firewall di Windows e il servizio in ascolto anche fuori da questo PC.
/// La regola è l'unica fonte di verità: all'avvio lo stato si legge da lì.
/// </summary>
public sealed class LanAccess
{
    public const string RuleName = "SideDeck";

    private const int ProtocolTcp = 6;
    private const int DirectionIn = 1;
    private const int ActionAllow = 1;
    private const int ProfilePrivate = 2;

    private readonly int _port;
    private volatile bool _open;

    public LanAccess(int port)
    {
        _port = port;
        _open = ReadRule();
    }

    public bool IsOpen => _open;

    private static dynamic Policy() =>
        Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!)!;

    /// <summary>La regola esiste, è attiva e riguarda la porta giusta?</summary>
    private bool ReadRule()
    {
        try
        {
            dynamic rule = Policy().Rules.Item(RuleName);
            return (bool)rule.Enabled && (string)rule.LocalPorts == _port.ToString();
        }
        catch
        {
            return false; // regola assente (o firewall non interrogabile): accesso chiuso
        }
    }

    /// <summary>Crea la regola: solo questo programma, solo questa porta, solo reti private, solo la sottorete locale.</summary>
    public void Open()
    {
        var policy = Policy();
        RemoveAll(policy);

        dynamic rule = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule", throwOnError: true)!)!;
        rule.Name = RuleName;
        rule.Description = "Dashboard sensori SideDeck: accesso dalla rete locale privata.";
        rule.ApplicationName = Environment.ProcessPath;
        rule.Protocol = ProtocolTcp; // va impostato prima delle porte
        rule.LocalPorts = _port.ToString();
        rule.RemoteAddresses = "LocalSubnet";
        rule.Direction = DirectionIn;
        rule.Action = ActionAllow;
        rule.Profiles = ProfilePrivate;
        rule.Enabled = true;
        policy.Rules.Add(rule);
        _open = true;
    }

    public void Close()
    {
        RemoveAll(Policy());
        _open = false;
    }

    private static void RemoveAll(dynamic policy)
    {
        // Più regole possono avere lo stesso nome: Remove ne toglie una per volta.
        for (var i = 0; i < 8; i++)
        {
            try { _ = policy.Rules.Item(RuleName); } catch { return; }
            policy.Rules.Remove(RuleName);
        }
    }

    /// <summary>Indirizzi IPv4 delle schede fisiche collegate a una rete con gateway: quelli da scrivere sul tablet.</summary>
    public static List<string> LanAddresses()
    {
        var list = new List<string>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is not (NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)) continue;
                var props = nic.GetIPProperties();
                if (!props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
                foreach (var a in props.UnicastAddresses)
                    if (a.Address.AddressFamily == AddressFamily.InterNetwork) list.Add(a.Address.ToString());
            }
        }
        catch { /* elenco vuoto: le Impostazioni lo segnalano */ }
        return list;
    }
}
