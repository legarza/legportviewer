// SPDX-License-Identifier: Apache-2.0
namespace LEGPortViewer.Core.Services;

/// <summary>Maps common port numbers to a short service label. Returns constants only.</summary>
public static class WellKnownServices
{
    public static string? Get(int port) => port switch
    {
        21 => "FTP",
        22 => "SSH",
        23 => "Telnet",
        25 => "SMTP",
        53 => "DNS",
        67 or 68 => "DHCP",
        80 => "HTTP",
        110 => "POP3",
        123 => "NTP",
        135 => "MS RPC",
        139 or 445 => "SMB",
        143 => "IMAP",
        389 => "LDAP",
        443 => "HTTPS",
        631 => "CUPS",
        1433 => "SQL Server",
        1521 => "Oracle DB",
        1883 => "MQTT",
        2375 or 2376 => "Docker",
        3000 => "Node/React",
        3306 => "MySQL",
        3389 => "RDP",
        4200 => "Angular",
        4222 => "NATS",
        5000 => "Flask/.NET",
        5173 => "Vite",
        5353 => "mDNS",
        5432 => "PostgreSQL",
        5672 => "RabbitMQ",
        5900 => "VNC",
        6379 => "Redis",
        6443 => "Kubernetes API",
        8000 => "Django/HTTP",
        8080 => "HTTP Alt",
        8443 => "HTTPS Alt",
        8888 => "Jupyter",
        9000 => "PHP-FPM/Portainer",
        9090 => "Prometheus",
        9092 => "Kafka",
        9200 => "Elasticsearch",
        11211 => "Memcached",
        27017 => "MongoDB",
        _ => null,
    };
}
