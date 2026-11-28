using System;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Moku.Core.Deck;

public static class DeckCertificate
{
	private static readonly TimeSpan Lifetime = TimeSpan.FromDays(825);

	private static readonly TimeSpan RenewBefore = TimeSpan.FromDays(30);

	public static byte[] Create(IPAddress address, string pcName, DateTimeOffset now)
	{
		using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
		string text = new string(pcName.Where(delegate(char c)
		{
			bool flag = char.IsAsciiLetterOrDigit(c);
			if (!flag)
			{
				bool flag2 = ((c == ' ' || c == '-') ? true : false);
				flag = flag2;
			}
			return flag;
		}).ToArray());
		CertificateRequest certificateRequest = new CertificateRequest(("CN=Moku PC Deck " + text).Trim(), key, HashAlgorithmName.SHA256);
		SubjectAlternativeNameBuilder subjectAlternativeNameBuilder = new SubjectAlternativeNameBuilder();
		subjectAlternativeNameBuilder.AddIpAddress(address);
		certificateRequest.CertificateExtensions.Add(subjectAlternativeNameBuilder.Build());
		certificateRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: false, hasPathLengthConstraint: false, 0, critical: true));
		certificateRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
		certificateRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection
		{
			new Oid("1.3.6.1.5.5.7.3.1")
		}, critical: false));
		using X509Certificate2 x509Certificate = certificateRequest.CreateSelfSigned(now.AddDays(-1.0), now + Lifetime);
		return x509Certificate.Export(X509ContentType.Pfx);
	}

	public static X509Certificate2 Load(byte[] pkcs12)
	{
		return X509CertificateLoader.LoadPkcs12(pkcs12, null, X509KeyStorageFlags.UserKeySet);
	}

	public static bool Serves(X509Certificate2 certificate, IPAddress address, DateTimeOffset now)
	{
		if (now + RenewBefore >= certificate.NotAfter)
		{
			return false;
		}
		foreach (X509SubjectAlternativeNameExtension item in certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>())
		{
			if (item.EnumerateIPAddresses().Contains(address))
			{
				return true;
			}
		}
		return false;
	}
}
