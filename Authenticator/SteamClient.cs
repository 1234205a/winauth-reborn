/*
 * Copyright (C) 2015 Colin Mackie.
 * This software is distributed under the terms of the GNU General Public License.
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <http://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Specialized;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;

using NLog;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
#if NETFX_4
using System.Runtime.Serialization;
using System.Threading.Tasks;
#endif

namespace WinAuth
{
	/// <summary>
	/// SteamClient for logging and getting/accepting/rejecting trade confirmations
	/// Updated to use Steam IAuthenticationService and mobileconf/getlist JSON APIs.
	/// </summary>
	public class SteamClient : IDisposable
	{
		/// <summary>
		/// URLs for all mobile services
		/// </summary>
		private const string COMMUNITY_DOMAIN = "steamcommunity.com";
		private const string STORE_DOMAIN = "store.steampowered.com";
		private const string COMMUNITY_BASE = "https://" + COMMUNITY_DOMAIN;
		private static string WEBAPI_BASE = "https://api.steampowered.com";
		private static string API_GET_RSA_KEY = WEBAPI_BASE + "/IAuthenticationService/GetPasswordRSAPublicKey/v1/";
		private static string API_BEGIN_AUTH = WEBAPI_BASE + "/IAuthenticationService/BeginAuthSessionViaCredentials/v1/";
		private static string API_UPDATE_GUARD = WEBAPI_BASE + "/IAuthenticationService/UpdateAuthSessionWithSteamGuardCode/v1/";
		private static string API_POLL_AUTH = WEBAPI_BASE + "/IAuthenticationService/PollAuthSessionStatus/v1/";
		private static string API_GENERATE_ACCESS_TOKEN = WEBAPI_BASE + "/IAuthenticationService/GenerateAccessTokenForApp/v1/";

		/// <summary>
		/// Default mobile user agents
		/// </summary>
		private const string USERAGENT = "Dalvik/2.1.0 (Linux; U; Android 9; Valve Steam App Version/3)";
		private const string AUTH_USERAGENT = "okhttp/4.9.2";
		private const string MOBILE_CLIENT_VERSION = "777777 3.10.3";
		private const string MOBILE_AUTH_COOKIE_HEADER = "mobileClient=android; mobileClientVersion=777777 3.10.3";

		/// <summary>
		/// Number of Confirmation retries
		/// </summary>
		private const int DEFAULT_CONFIRMATIONPOLLER_RETRIES = 3;

		/// <summary>
		/// Delay between trade confirmation events
		/// </summary>
		public const int CONFIRMATION_EVENT_DELAY = 1000;

		/// <summary>
		/// Action for Confirmation polling
		/// </summary>
		public enum PollerAction
		{
			None = 0,
			Notify = 1,
			AutoConfirm = 2,
			SilentAutoConfirm = 3
		}

		/// <summary>
		/// Create logger
		/// </summary>
		private static ILogger Logger = LogManager.GetCurrentClassLogger();

		/// <summary>
		/// Ensure TLS 1.2 is enabled for Steam endpoints
		/// </summary>
		static SteamClient()
		{
			try
			{
				ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
			}
			catch (Exception)
			{
			}
		}

		/// <summary>
		/// Response envelope for IAuthenticationService WebAPI calls
		/// </summary>
		private class AuthApiResponse
		{
			public int EResult;
			public string ErrorMessage;
			public string Body;
		}

		/// <summary>
		/// Hold the Confirmation polling data
		/// </summary>
		public class ConfirmationPoller
		{
			/// <summary>
			/// Seconds between polls (WinAuth UI stores minutes here)
			/// </summary>
			public int Duration;

			/// <summary>
			/// Action for new Confirmation
			/// </summary>
			public PollerAction Action;

			/// <summary>
			/// List of current Confirmations ids
			/// </summary>
			public List<string> Ids;

			/// <summary>
			/// Create new ConfirmationPoller object
			/// </summary>
			public ConfirmationPoller()
			{
			}

			/// <summary>
			/// Create a JSON string of the object
			/// </summary>
			/// <returns></returns>
			public override string ToString()
			{
				if (Duration == 0)
				{
					return "null";
				}
				else
				{
					List<string> props = new List<string>();

					props.Add("\"duration\":" + this.Duration);
					props.Add("\"action\":" + (int)this.Action);
					if (this.Ids != null)
					{
						props.Add("\"ids\":[" + (this.Ids.Count != 0 ? "\"" + string.Join("\",\"", this.Ids.ToArray()) + "\"" : string.Empty) + "]");
					}

					return "{" + string.Join(",", props.ToArray()) + "}";
				}
			}

			/// <summary>
			/// Create a new ConfirmationPoller from a JSON string
			/// </summary>
			/// <param name="json">JSON string</param>
			/// <returns>new ConfirmationPoller or null</returns>
			public static ConfirmationPoller FromJSON(string json)
			{
				if (string.IsNullOrEmpty(json) == true || json == "null")
				{
					return null;
				}
				var poller = FromJSON(JObject.Parse(json));
				return (poller != null && poller.Duration != 0 ? poller : null);
			}

			/// <summary>
			/// Create a new ConfirmationPoller from a JToken
			/// </summary>
			/// <param name="tokens">existing JToken</param>
			/// <returns></returns>
			public static ConfirmationPoller FromJSON(JToken tokens)
			{
				if (tokens == null || tokens.Type == JTokenType.Null)
				{
					return null;
				}

				var poller = new ConfirmationPoller();

				var token = tokens.SelectToken("duration");
				if (token != null)
				{
					poller.Duration = token.Value<int>();
				}
				token = tokens.SelectToken("action");
				if (token != null)
				{
					poller.Action = (PollerAction)token.Value<int>();
				}
				token = tokens.SelectToken("ids");
				if (token != null)
				{
					poller.Ids = token.ToObject<List<string>>();
				}

				return (poller.Duration != 0 ? poller : null);
			}
		}

		/// <summary>
		/// A class for a single confirmation
		/// </summary>
		public class Confirmation
		{
			public string Id;
			public string Key;
			public bool Offline;
			public bool IsNew;
			public string Image;
			public string Details;
			public string Traded;
			public string When;
		}

		/// <summary>
		/// Session state to remember logins
		/// </summary>
		public class SteamSession
		{
			/// <summary>
			/// User's steam ID
			/// </summary>
			public string SteamId;

			/// <summary>
			/// Current cookies
			/// </summary>
			public CookieContainer Cookies;

			/// <summary>
			/// Legacy authorization token (kept for source compatibility)
			/// </summary>
			public string OAuthToken;

			/// <summary>
			/// Modern Steam refresh token (JWT)
			/// </summary>
			public string RefreshToken;

			/// <summary>
			/// Modern Steam access token (JWT)
			/// </summary>
			public string AccessToken;

			/// <summary>
			/// Steam web sessionid cookie value
			/// </summary>
			public string SessionId;

			/// <summary>
			/// UMQ id
			/// </summary>
			public string UmqId;

			/// <summary>
			/// Message id
			/// </summary>
			public int MessageId;

			/// <summary>
			/// Current polling state
			/// </summary>
			public ConfirmationPoller Confirmations;

			/// <summary>
			/// Create Session instance
			/// </summary>
			public SteamSession()
			{
				Clear();
			}

			/// <summary>
			/// Create session instance from existing json data
			/// </summary>
			/// <param name="json">json session data</param>
			public SteamSession(string json) : this()
			{
				if (string.IsNullOrEmpty(json) == false)
				{
					try
					{
						this.FromJson(json);
					}
					catch (Exception)
					{
						// invalid json
					}
				}
			}

			/// <summary>
			/// Clear the session
			/// </summary>
			public void Clear()
			{
				this.RefreshToken = null;
				this.AccessToken = null;
				this.SessionId = null;
				this.OAuthToken = null;
				this.UmqId = null;
				this.Cookies = new CookieContainer();
				this.Confirmations = null;
			}

			/// <summary>
			/// Resolve Steam_Language cookie value from current UI culture
			/// </summary>
			public static string GetSteamLanguage()
			{
				string cultureName = System.Threading.Thread.CurrentThread.CurrentUICulture.Name ?? string.Empty;
				if (cultureName.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase)
					|| cultureName.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase)
					|| cultureName.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase)
					|| cultureName.IndexOf("Hant", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return "tchinese";
				}
				if (cultureName.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
				{
					return "schinese";
				}
				return "english";
			}

			/// <summary>
			/// Build standard Steam web cookies for community &amp; store domains
			/// </summary>
			public void ApplySessionCookies()
			{
				if (string.IsNullOrEmpty(this.SessionId) == true)
				{
					this.SessionId = GenerateRandomHex(32);
				}

				this.Cookies = new CookieContainer();

				if (string.IsNullOrEmpty(this.SteamId) == false && string.IsNullOrEmpty(this.AccessToken) == false)
				{
					string loginSecure = this.SteamId + "%7C%7C" + this.AccessToken;
					string steamLang = GetSteamLanguage();
					string[] domains = new string[] { COMMUNITY_DOMAIN, STORE_DOMAIN };
					foreach (string domain in domains)
					{
						this.Cookies.Add(new Cookie("steamLoginSecure", loginSecure, "/", domain));
						this.Cookies.Add(new Cookie("sessionid", this.SessionId, "/", domain));
						this.Cookies.Add(new Cookie("mobileClient", "android", "/", domain));
						this.Cookies.Add(new Cookie("mobileClientVersion", MOBILE_CLIENT_VERSION, "/", domain));
						this.Cookies.Add(new Cookie("Steam_Language", steamLang, "/", domain));
					}
				}
			}

			/// <summary>
			/// Get session data that can be saved and imported
			/// </summary>
			/// <returns></returns>
			public override string ToString()
			{
				JObject obj = new JObject();
				obj["steamid"] = this.SteamId ?? string.Empty;
				obj["refreshtoken"] = this.RefreshToken ?? string.Empty;
				obj["accesstoken"] = this.AccessToken ?? string.Empty;
				obj["sessionid"] = this.SessionId ?? string.Empty;
				if (this.Cookies != null)
				{
					try
					{
						obj["cookies"] = this.Cookies.GetCookieHeader(new Uri(COMMUNITY_BASE + "/"));
					}
					catch (Exception)
					{
						obj["cookies"] = string.Empty;
					}
				}
				else
				{
					obj["cookies"] = string.Empty;
				}
				if (this.Confirmations != null)
				{
					obj["confs"] = JObject.Parse(this.Confirmations.ToString());
				}
				else
				{
					obj["confs"] = JValue.CreateNull();
				}
				return obj.ToString(Formatting.None);
			}

			/// <summary>
			/// Convert json data into session
			/// </summary>
			/// <param name="json"></param>
			private void FromJson(string json)
			{
				var tokens = JObject.Parse(json);
				var token = tokens.SelectToken("steamid");
				if (token != null)
				{
					this.SteamId = token.Value<string>();
				}
				token = tokens.SelectToken("refreshtoken");
				if (token != null)
				{
					this.RefreshToken = token.Value<string>();
				}
				token = tokens.SelectToken("accesstoken");
				if (token != null)
				{
					this.AccessToken = token.Value<string>();
				}
				token = tokens.SelectToken("sessionid");
				if (token != null)
				{
					this.SessionId = token.Value<string>();
				}
				token = tokens.SelectToken("cookies");
				if (token != null && string.IsNullOrEmpty(token.Value<string>()) == false)
				{
					this.Cookies = new CookieContainer();

					// Net3.5 has a bug that prepends "." to domain, e.g. ".steamcommunity.com"
					var uri = new Uri(COMMUNITY_BASE + "/");
					var match = Regex.Match(token.Value<string>(), @"([^=]+)=([^;]*);?", RegexOptions.Singleline);
					while (match.Success == true)
					{
						this.Cookies.Add(uri, new Cookie(match.Groups[1].Value.Trim(), match.Groups[2].Value.Trim()));
						match = match.NextMatch();
					}
				}
				token = tokens.SelectToken("confs");
				if (token != null && token.Type != JTokenType.Null)
				{
					this.Confirmations = ConfirmationPoller.FromJSON(token);
				}

				// If only legacy oauthtoken existed (no modern refreshtoken or accesstoken), do not treat as logged in
				if (string.IsNullOrEmpty(this.RefreshToken) == true && string.IsNullOrEmpty(this.AccessToken) == true)
				{
					this.OAuthToken = null;
					this.Confirmations = null;
					this.Cookies = new CookieContainer();
					return;
				}

				if (string.IsNullOrEmpty(this.SteamId) == true && string.IsNullOrEmpty(this.RefreshToken) == false)
				{
					this.SteamId = GetJwtSubject(this.RefreshToken);
				}
				if (string.IsNullOrEmpty(this.SteamId) == true && string.IsNullOrEmpty(this.AccessToken) == false)
				{
					this.SteamId = GetJwtSubject(this.AccessToken);
				}

				if (string.IsNullOrEmpty(this.SteamId) == false && string.IsNullOrEmpty(this.AccessToken) == false)
				{
					ApplySessionCookies();
				}
			}

			/// <summary>
			/// Generate a random hex string of the specified length
			/// </summary>
			private static string GenerateRandomHex(int digits)
			{
				byte[] buffer = new byte[(digits + 1) / 2];
				using (var rng = new RNGCryptoServiceProvider())
				{
					rng.GetBytes(buffer);
				}
				string hex = BitConverter.ToString(buffer).Replace("-", string.Empty);
				return hex.Length > digits ? hex.Substring(0, digits) : hex;
			}
		}

		/// <summary>
		/// Decode the payload segment of a JWT into a JObject
		/// </summary>
		public static JObject ParseJwtPayload(string token)
		{
			if (string.IsNullOrEmpty(token) == true)
			{
				return null;
			}
			try
			{
				string[] parts = token.Split('.');
				if (parts.Length < 2)
				{
					return null;
				}
				string base64 = parts[1].Replace('-', '+').Replace('_', '/');
				int mod4 = base64.Length % 4;
				if (mod4 > 0)
				{
					base64 += new string('=', 4 - mod4);
				}
				byte[] bytes = Convert.FromBase64String(base64);
				string json = Encoding.UTF8.GetString(bytes);
				return JObject.Parse(json);
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>
		/// Get JWT expiration time (Unix seconds) or 0 on failure
		/// </summary>
		public static long GetJwtExpiry(string token)
		{
			JObject payload = ParseJwtPayload(token);
			if (payload == null)
			{
				return 0;
			}
			JToken exp = payload["exp"];
			if (exp == null)
			{
				return 0;
			}
			try
			{
				return exp.Value<long>();
			}
			catch (Exception)
			{
				return 0;
			}
		}

		/// <summary>
		/// Get JWT subject (SteamID) or null on failure
		/// </summary>
		public static string GetJwtSubject(string token)
		{
			JObject payload = ParseJwtPayload(token);
			if (payload == null)
			{
				return null;
			}
			JToken sub = payload["sub"];
			return sub != null ? sub.Value<string>() : null;
		}

		/// <summary>
		/// Get current UTC Unix timestamp in seconds
		/// </summary>
		private static long GetCurrentUnixSeconds()
		{
			return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
		}

		/// <summary>
		/// Return true if JWT is empty, unparseable, or expiring within skewSeconds
		/// </summary>
		public static bool IsTokenExpired(string token, int skewSeconds = 60)
		{
			if (string.IsNullOrEmpty(token) == true)
			{
				return true;
			}
			long exp = GetJwtExpiry(token);
			if (exp <= 0)
			{
				return true;
			}
			return (GetCurrentUnixSeconds() + skewSeconds) >= exp;
		}

		/// <summary>
		/// Return true if refresh token is expired or will expire within 24 hours
		/// </summary>
		public static bool IsRefreshTokenNearExpiry(string token)
		{
			return IsTokenExpired(token, 24 * 60 * 60);
		}

		/// <summary>
		/// Login state fields
		/// </summary>
		public bool InvalidLogin;
		public bool RequiresCaptcha;
		public string CaptchaId;
		public string CaptchaUrl;
		public bool Requires2FA;
		public bool RequiresEmailAuth;
		public string EmailDomain;
		public string Error;

		/// <summary>
		/// Current session
		/// </summary>
		public SteamSession Session;

		/// <summary>
		/// Current authenticator
		/// </summary>
		public SteamAuthenticator Authenticator;

#if NETFX_4
		/// <summary>
		/// Cancellation token for poller
		/// </summary>
		private CancellationTokenSource _pollerCancellation;
#endif
#if NETFX_3
		/// <summary>
		/// Cancellation token for poller
		/// </summary>
		private ManualResetEvent _pollerCancellation;
#endif

		/// <summary>
		/// Number of Confirmation retries
		/// </summary>
		public int ConfirmationPollerRetries = DEFAULT_CONFIRMATIONPOLLER_RETRIES;

		/// <summary>
		/// Create a new SteamClient
		/// </summary>
		public SteamClient(SteamAuthenticator auth, string session = null)
		{
			this.Authenticator = auth;
			this.Session = new SteamSession(session);

#if NETFX_4
			if (this.Session.Confirmations != null)
			{
				if (this.IsLoggedIn() == false)
				{
					this.Session.Confirmations = null;
				}
				else
				{
					Task.Factory.StartNew(() =>
					{
						Refresh();
						PollConfirmations(this.Session.Confirmations);
					});
				}
			}
#endif
#if NETFX_3
			if (this.Session.Confirmations != null)
			{
				if (this.IsLoggedIn() == false)
				{
					this.Session.Confirmations = null;
				}
				else
				{
					Refresh();
					PollConfirmations(this.Session.Confirmations);
				}
			}
#endif
		}

		/// <summary>
		/// Finalizer
		/// </summary>
		~SteamClient()
		{
			Dispose(false);
		}

		/// <summary>
		/// Dispose the object
		/// </summary>
		public void Dispose()
		{
			Dispose(true);
			GC.SuppressFinalize(this);
		}

		/// <summary>
		/// Dispose this object
		/// </summary>
		/// <param name="disposing"></param>
		protected virtual void Dispose(bool disposing)
		{
			if (disposing)
			{
				// clear resources
			}

#if NETFX_4
			if (_pollerCancellation != null)
			{
				_pollerCancellation.Cancel();
				_pollerCancellation = null;
			}
#endif
#if NETFX_3
			if (_pollerCancellation != null)
			{
				_pollerCancellation.Set();
				_pollerCancellation = null;
			}
#endif
		}

		/// <summary>
		/// Clear the client state
		/// </summary>
		public void Clear()
		{
			this.InvalidLogin = false;
			this.RequiresCaptcha = false;
			this.CaptchaId = null;
			this.CaptchaUrl = null;
			this.RequiresEmailAuth = false;
			this.EmailDomain = null;
			this.Requires2FA = false;
			this.Error = null;

			this.Session.Clear();
		}

		/// <summary>
		/// Check if user is logged in with a modern Steam token
		/// </summary>
		/// <returns></returns>
		public bool IsLoggedIn()
		{
			return (this.Session != null
				&& string.IsNullOrEmpty(this.Session.SteamId) == false
				&& (string.IsNullOrEmpty(this.Session.RefreshToken) == false || string.IsNullOrEmpty(this.Session.AccessToken) == false));
		}

		/// <summary>
		/// Login to Steam using IAuthenticationService credentials flow
		/// </summary>
		/// <param name="username"></param>
		/// <param name="password"></param>
		/// <param name="captchaId"></param>
		/// <param name="captchaText"></param>
		/// <returns>true if successful</returns>
		public bool Login(string username, string password, string captchaId = null, string captchaText = null)
		{
			this.InvalidLogin = false;
			this.RequiresCaptcha = false;
			this.CaptchaId = null;
			this.CaptchaUrl = null;
			this.RequiresEmailAuth = false;
			this.EmailDomain = null;
			this.Requires2FA = false;
			this.Error = null;

			if (this.IsLoggedIn() == true)
			{
				return true;
			}

			if (string.IsNullOrEmpty(username) == true || string.IsNullOrEmpty(password) == true)
			{
				this.InvalidLogin = true;
				this.Error = "Incorrect Login";
				return false;
			}

			// Sync clock with Steam before generating TOTP code
			if (this.Authenticator != null)
			{
				try
				{
					this.Authenticator.Sync();
				}
				catch (Exception)
				{
				}
			}

			// Step 1: Get RSA public key
			NameValueCollection rsaQuery = new NameValueCollection();
			rsaQuery.Add("account_name", username);
			rsaQuery.Add("origin", "SteamMobile");

			AuthApiResponse rsaApiResp;
			try
			{
				rsaApiResp = AuthApiRequest(API_GET_RSA_KEY, "GET", rsaQuery);
			}
			catch (Exception ex)
			{
				this.InvalidLogin = true;
				this.Error = "获取 Steam RSA 公钥失败: " + ex.Message;
				return false;
			}

			if (rsaApiResp.EResult != 1 || string.IsNullOrEmpty(rsaApiResp.Body) == true)
			{
				this.InvalidLogin = true;
				this.Error = "获取 Steam RSA 公钥失败 (EResult " + rsaApiResp.EResult + ")"
					+ (string.IsNullOrEmpty(rsaApiResp.ErrorMessage) == false ? ": " + rsaApiResp.ErrorMessage : string.Empty);
				return false;
			}

			string publicMod;
			string publicExp;
			string timestampStr;
			try
			{
				JObject rsaJson = JObject.Parse(rsaApiResp.Body);
				JToken rsaBody = rsaJson["response"];
				if (rsaBody == null || rsaBody["publickey_mod"] == null || rsaBody["publickey_exp"] == null || rsaBody["timestamp"] == null)
				{
					this.InvalidLogin = true;
					this.Error = "获取 Steam RSA 公钥失败: 响应缺少字段";
					return false;
				}
				publicMod = rsaBody["publickey_mod"].Value<string>();
				publicExp = rsaBody["publickey_exp"].Value<string>();
				timestampStr = rsaBody["timestamp"].Value<string>();
			}
			catch (Exception ex)
			{
				this.InvalidLogin = true;
				this.Error = "解析 Steam RSA 公钥失败: " + ex.Message;
				return false;
			}

			// Step 2: Encrypt password using RSA PKCS#1 v1.5
			string encryptedPassword64;
			using (var rsa = new RSACryptoServiceProvider())
			{
				byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
				RSAParameters p = rsa.ExportParameters(false);
				p.Exponent = StringToByteArray(publicExp);
				p.Modulus = StringToByteArray(publicMod);
				rsa.ImportParameters(p);
				byte[] encryptedPassword = rsa.Encrypt(passwordBytes, false);
				encryptedPassword64 = Convert.ToBase64String(encryptedPassword);
			}

			// Step 3: BeginAuthSessionViaCredentials
			JObject beginPayload = new JObject();
			beginPayload["account_name"] = username;
			beginPayload["encrypted_password"] = encryptedPassword64;
			beginPayload["encryption_timestamp"] = Convert.ToUInt64(timestampStr);
			beginPayload["remember_login"] = true;
			beginPayload["persistence"] = 1;
			beginPayload["website_id"] = "Mobile";

			JObject deviceDetails = new JObject();
			deviceDetails["device_friendly_name"] = "Galaxy S25";
			deviceDetails["platform_type"] = 3;
			deviceDetails["os_type"] = -500;
			deviceDetails["gaming_device_type"] = 528;
			beginPayload["device_details"] = deviceDetails;

			NameValueCollection beginForm = new NameValueCollection();
			beginForm.Add("input_json", beginPayload.ToString(Formatting.None));

			AuthApiResponse beginApiResp;
			try
			{
				beginApiResp = AuthApiRequest(API_BEGIN_AUTH, "POST", beginForm);
			}
			catch (Exception ex)
			{
				this.InvalidLogin = true;
				this.Error = "Steam 登录请求失败: " + ex.Message;
				return false;
			}

			if (beginApiResp.EResult == 5)
			{
				this.InvalidLogin = true;
				this.Error = "Incorrect Login";
				return false;
			}
			if (beginApiResp.EResult == 84)
			{
				this.InvalidLogin = true;
				this.Error = "Steam 登录尝试过于频繁，请稍后再试 (EResult 84)";
				return false;
			}
			if (beginApiResp.EResult != 1 || string.IsNullOrEmpty(beginApiResp.Body) == true)
			{
				this.InvalidLogin = true;
				this.Error = "Steam 登录失败 (EResult " + beginApiResp.EResult + ")"
					+ (string.IsNullOrEmpty(beginApiResp.ErrorMessage) == false ? ": " + beginApiResp.ErrorMessage : string.Empty);
				return false;
			}

			string clientId;
			string requestId;
			string steamId;
			double interval = 5.0;
			bool hasDeviceCode = false;
			bool hasNone = false;
			bool hasEmail = false;
			try
			{
				JObject beginJson = JObject.Parse(beginApiResp.Body);
				JToken resp = beginJson["response"];
				if (resp == null || resp["client_id"] == null || resp["request_id"] == null)
				{
					this.InvalidLogin = true;
					this.Error = "Steam 登录响应缺少会话字段";
					return false;
				}
				clientId = resp["client_id"].Value<string>();
				requestId = resp["request_id"].Value<string>();
				steamId = resp["steamid"] != null ? resp["steamid"].Value<string>() : string.Empty;
				if (resp["interval"] != null)
				{
					interval = resp["interval"].Value<double>();
				}
				JArray allowed = resp["allowed_confirmations"] as JArray;
				if (allowed != null)
				{
					foreach (JToken c in allowed)
					{
						JToken typeToken = c["confirmation_type"];
						if (typeToken == null)
						{
							continue;
						}
						int cType = typeToken.Value<int>();
						if (cType == 1)
						{
							hasNone = true;
						}
						else if (cType == 2 || cType == 5)
						{
							hasEmail = true;
						}
						else if (cType == 3)
						{
							hasDeviceCode = true;
						}
					}
				}
			}
			catch (Exception ex)
			{
				this.InvalidLogin = true;
				this.Error = "解析 Steam 登录响应失败: " + ex.Message;
				return false;
			}

			// Step 4: Submit Steam Guard mobile code if required
			if (hasDeviceCode == true)
			{
				string code = this.Authenticator != null ? this.Authenticator.CurrentCode : string.Empty;
				if (string.IsNullOrEmpty(code) == true)
				{
					this.Requires2FA = true;
					this.Error = "无法生成 Steam 手机令牌动态码";
					return false;
				}

				JObject guardPayload = new JObject();
				guardPayload["client_id"] = clientId;
				guardPayload["steamid"] = steamId;
				guardPayload["code"] = code;
				guardPayload["code_type"] = 3;

				NameValueCollection guardForm = new NameValueCollection();
				guardForm.Add("input_json", guardPayload.ToString(Formatting.None));

				AuthApiResponse guardResp;
				try
				{
					guardResp = AuthApiRequest(API_UPDATE_GUARD, "POST", guardForm);
				}
				catch (Exception ex)
				{
					this.Error = "提交 Steam 手机令牌验证码失败: " + ex.Message;
					return false;
				}

				if (guardResp.EResult == 88 || guardResp.EResult == 89)
				{
					this.Requires2FA = true;
					this.Error = "Steam 手机令牌验证码不匹配，请检查系统时间或确认此令牌属于该账号";
					return false;
				}
				if (guardResp.EResult != 1)
				{
					this.Error = "提交 Steam 手机令牌验证码失败 (EResult " + guardResp.EResult + ")"
						+ (string.IsNullOrEmpty(guardResp.ErrorMessage) == false ? ": " + guardResp.ErrorMessage : string.Empty);
					return false;
				}
			}
			else if (hasNone == false)
			{
				if (hasEmail == true)
				{
					this.RequiresEmailAuth = true;
					this.Error = "该账号未绑定此手机令牌，Steam 要求邮箱验证码";
					return false;
				}
			}

			// Step 5: Poll auth session status for refresh/access tokens
			int pollDelayMs = (int)(interval * 1000.0);
			if (pollDelayMs < 1000)
			{
				pollDelayMs = 1000;
			}
			else if (pollDelayMs > 5000)
			{
				pollDelayMs = 5000;
			}

			for (int attempt = 0; attempt < 5; attempt++)
			{
				if (attempt > 0)
				{
					Thread.Sleep(pollDelayMs);
				}

				JObject pollPayload = new JObject();
				pollPayload["client_id"] = clientId;
				pollPayload["request_id"] = requestId;

				NameValueCollection pollForm = new NameValueCollection();
				pollForm.Add("input_json", pollPayload.ToString(Formatting.None));

				AuthApiResponse pollResp;
				try
				{
					pollResp = AuthApiRequest(API_POLL_AUTH, "POST", pollForm);
				}
				catch (Exception ex)
				{
					this.Error = "轮询 Steam 登录状态失败: " + ex.Message;
					return false;
				}

				if (pollResp.EResult != 1)
				{
					this.Error = "轮询 Steam 登录状态失败 (EResult " + pollResp.EResult + ")"
						+ (string.IsNullOrEmpty(pollResp.ErrorMessage) == false ? ": " + pollResp.ErrorMessage : string.Empty);
					return false;
				}

				if (string.IsNullOrEmpty(pollResp.Body) == true)
				{
					continue;
				}

				JObject pollJson = JObject.Parse(pollResp.Body);
				JToken resp = pollJson["response"];
				if (resp == null)
				{
					continue;
				}

				JToken newClientId = resp["new_client_id"];
				if (newClientId != null && string.IsNullOrEmpty(newClientId.Value<string>()) == false)
				{
					clientId = newClientId.Value<string>();
				}

				string refreshToken = resp["refresh_token"] != null ? resp["refresh_token"].Value<string>() : null;
				string accessToken = resp["access_token"] != null ? resp["access_token"].Value<string>() : null;

				if (string.IsNullOrEmpty(refreshToken) == false)
				{
					this.Session.RefreshToken = refreshToken;
					this.Session.AccessToken = accessToken;
					this.Session.SteamId = string.IsNullOrEmpty(steamId) == false ? steamId : GetJwtSubject(refreshToken);
					this.Session.OAuthToken = null;

					if (string.IsNullOrEmpty(this.Session.AccessToken) == true)
					{
						Refresh();
					}

					this.Session.ApplySessionCookies();
					return true;
				}
			}

			this.Error = "Steam 登录超时，未能获取到会话令牌";
			return false;
		}

		/// <summary>
		/// Logout of the current session
		/// </summary>
		public void Logout()
		{
			PollConfirmationsStop();
			Clear();
		}

		/// <summary>
		/// Refresh the login session access token (and optionally refresh token) via IAuthenticationService
		/// </summary>
		/// <returns>true if successful</returns>
		public bool Refresh()
		{
			try
			{
				if (this.Session == null || string.IsNullOrEmpty(this.Session.RefreshToken) == true)
				{
					return false;
				}
				if (IsTokenExpired(this.Session.RefreshToken, 30) == true)
				{
					return false;
				}

				if (string.IsNullOrEmpty(this.Session.SteamId) == true)
				{
					this.Session.SteamId = GetJwtSubject(this.Session.RefreshToken);
				}
				if (string.IsNullOrEmpty(this.Session.SteamId) == true)
				{
					return false;
				}

				bool allowRenewal = IsRefreshTokenNearExpiry(this.Session.RefreshToken);

				NameValueCollection form = new NameValueCollection();
				form.Add("refresh_token", this.Session.RefreshToken);
				form.Add("steamid", this.Session.SteamId);
				form.Add("renewal_type", allowRenewal ? "1" : "0");

				AuthApiResponse apiResp = AuthApiRequest(API_GENERATE_ACCESS_TOKEN, "POST", form);
				if (apiResp.EResult != 1 || string.IsNullOrEmpty(apiResp.Body) == true)
				{
					return false;
				}

				JObject json = JObject.Parse(apiResp.Body);
				JToken resp = json["response"];
				if (resp == null)
				{
					return false;
				}

				string newAccessToken = resp["access_token"] != null ? resp["access_token"].Value<string>() : null;
				if (string.IsNullOrEmpty(newAccessToken) == true)
				{
					return false;
				}

				this.Session.AccessToken = newAccessToken;

				string newRefreshToken = resp["refresh_token"] != null ? resp["refresh_token"].Value<string>() : null;
				if (string.IsNullOrEmpty(newRefreshToken) == false)
				{
					this.Session.RefreshToken = newRefreshToken;
				}

				this.Session.ApplySessionCookies();
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>
		/// Delegate for Confirmation event
		/// </summary>
		/// <param name="sender"></param>
		/// <param name="newconfirmation">new Confirmation</param>
		/// <param name="action">action to be taken</param>
		public delegate void ConfirmationDelegate(object sender, Confirmation newconfirmation, PollerAction action);

		/// <summary>
		/// Delegate for Confirmation error
		/// </summary>
		/// <param name="sender"></param>
		/// <param name="message">error message</param>
		/// <param name="action">polling action</param>
		/// <param name="ex">optional exception</param>
		public delegate void ConfirmationErrorDelegate(object sender, string message, PollerAction action, Exception ex);

		/// <summary>
		/// Event fired for new Confirmation
		/// </summary>
		public event ConfirmationDelegate ConfirmationEvent;

		/// <summary>
		/// Event fired for error on polling
		/// </summary>
		public event ConfirmationErrorDelegate ConfirmationErrorEvent;

#if NETFX_40
		public static Task Delay(int milliseconds, CancellationToken cancel)
		{
			var tcs = new TaskCompletionSource<object>();
			cancel.Register(() => tcs.TrySetCanceled());
			Timer timer = new Timer(_ => tcs.TrySetResult(null));
			timer.Change(milliseconds, -1);
			return tcs.Task;
		}
#endif

#if NETFX_4
		/// <summary>
		/// Stop the current poller
		/// </summary>
		protected void PollConfirmationsStop()
		{
			// kill any existing poller
			if (_pollerCancellation != null)
			{
				_pollerCancellation.Cancel();
				_pollerCancellation = null;
			}
			this.Session.Confirmations = null;
		}

		/// <summary>
		/// Start a new poller
		/// </summary>
		/// <param name="poller"></param>
		public void PollConfirmations(ConfirmationPoller poller)
		{
			PollConfirmationsStop();

			if (poller == null || poller.Duration <= 0)
			{
				return;
			}

			this.Session.Confirmations = poller;

			_pollerCancellation = new CancellationTokenSource();
			var token = _pollerCancellation.Token;
			Task.Factory.StartNew(() => PollConfirmations(token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
		}

		/// <summary>
		/// Confirmation polling task
		/// </summary>
		/// <param name="cancel"></param>
		public async void PollConfirmations(CancellationToken cancel)
		{
			try
			{
				int retryCount = 0;
				while (!cancel.IsCancellationRequested && this.Session.Confirmations != null)
				{
					try
					{
						var confs = GetConfirmations();

						if (ConfirmationEvent != null)
						{
							var rand = new Random();
							foreach (var conf in confs)
							{
								if (cancel.IsCancellationRequested)
								{
									break;
								}

								DateTime start = DateTime.Now;

								ConfirmationEvent(this, conf, this.Session.Confirmations.Action);

								// Issue#339: add a delay for any autoconfs or notifications
								var delay = CONFIRMATION_EVENT_DELAY + rand.Next(CONFIRMATION_EVENT_DELAY / 2);
								var duration = (int)DateTime.Now.Subtract(start).TotalMilliseconds;
								if (delay > duration)
								{
									Thread.Sleep(delay - duration);
								}
							}
						}

						retryCount = 0;
					}
					catch (TaskCanceledException)
					{
						throw;
					}
					catch (Exception ex)
					{
						retryCount++;
						if (retryCount >= ConfirmationPollerRetries)
						{
							if (ConfirmationErrorEvent != null)
							{
								ConfirmationErrorEvent(this, "Failed to read confirmations", this.Session.Confirmations.Action, ex);
							}
						}
						else
						{
							// try and reset the session
							try
							{
								this.Refresh();
							}
							catch (Exception) { }
						}
					}

					if (this.Session.Confirmations != null)
					{
#if NETFX_40
						await Delay(this.Session.Confirmations.Duration * 60 * 1000, cancel);
#else
						await Task.Delay(this.Session.Confirmations.Duration * 60 * 1000, cancel);
#endif
					}
				}
			}
			catch (TaskCanceledException)
			{
			}
		}
#endif

#if NETFX_3
		/// <summary>
		/// Stop the current poller
		/// </summary>
		protected void PollConfirmationsStop()
		{
			if (_pollerCancellation != null)
			{
				_pollerCancellation.Set();
				_pollerCancellation = null;
			}
			this.Session.Confirmations = null;
		}

		/// <summary>
		/// Start a new poller
		/// </summary>
		/// <param name="poller"></param>
		public void PollConfirmations(ConfirmationPoller poller)
		{
			PollConfirmationsStop();

			if (poller == null || poller.Duration <= 0)
			{
				return;
			}

			this.Session.Confirmations = poller;

			_pollerCancellation = new ManualResetEvent(false);
			var thread = new Thread(new ParameterizedThreadStart(PollConfirmations));
			thread.IsBackground = true;
			thread.Start(_pollerCancellation);
		}

		/// <summary>
		/// Confirmation polling task
		/// </summary>
		/// <param name="p1"></param>
		public void PollConfirmations(object p1)
		{
			ManualResetEvent cancel = (ManualResetEvent)p1;
			lock (this.Session.Confirmations)
			{
				if (this.Session.Confirmations.Ids == null)
				{
					try
					{
						GetConfirmations();
					}
					catch (InvalidSteamRequestException)
					{
					}
				}
			}

			try
			{
				int retryCount = 0;
				while (this.Session.Confirmations != null && !cancel.WaitOne(this.Session.Confirmations.Duration * 60 * 1000))
				{
					try
					{
						List<string> currentIds;
						lock (this.Session.Confirmations)
						{
							currentIds = this.Session.Confirmations.Ids;
						}

						var confs = GetConfirmations();

						List<string> newIds;
						if (currentIds == null)
						{
							newIds = confs.Select(t => t.Id).ToList();
						}
						else
						{
							newIds = confs.Select(t => t.Id).Except(currentIds).ToList();
						}

						if (ConfirmationEvent != null && newIds.Count() != 0)
						{
							foreach (var confId in newIds)
							{
								var newConf = confs.Where(t => t.Id == confId).FirstOrDefault();
								if (newConf != null)
								{
									ConfirmationEvent(this, newConf, this.Session.Confirmations.Action);
								}
							}
						}

						retryCount = 0;
					}
					catch (Exception ex)
					{
						retryCount++;
						if (retryCount >= ConfirmationPollerRetries)
						{
							if (ConfirmationErrorEvent != null)
							{
								ConfirmationErrorEvent(this, "Failed to read confirmations", this.Session.Confirmations.Action, ex);
							}
						}
						else
						{
							try
							{
								this.Refresh();
							}
							catch (Exception) { }
						}
					}
				}
			}
			catch (ThreadAbortException)
			{
			}
		}
#endif

		/// <summary>
		/// Ensure access token is valid and cookies are populated
		/// </summary>
		private void EnsureValidAccessToken()
		{
			if (this.IsLoggedIn() == false)
			{
				throw new InvalidSteamRequestException("Session expired");
			}

			if (IsTokenExpired(this.Session.AccessToken, 60) == true)
			{
				if (Refresh() == false)
				{
					throw new InvalidSteamRequestException("Session expired");
				}
			}
			else
			{
				this.Session.ApplySessionCookies();
			}
		}

		/// <summary>
		/// Parse JSON response from mobileconf/getlist into Confirmation objects
		/// </summary>
		public static List<Confirmation> ParseConfirmationsJson(string json)
		{
			if (string.IsNullOrEmpty(json) == true)
			{
				throw new InvalidSteamRequestException("Empty response from Steam confirmations endpoint");
			}

			JObject root;
			try
			{
				root = JObject.Parse(json);
			}
			catch (Exception ex)
			{
				throw new InvalidSteamRequestException("Invalid JSON from Steam confirmations endpoint: " + ex.Message, ex);
			}

			bool needAuth = root["needauth"] != null && root["needauth"].Value<bool>() == true;
			bool success = root["success"] != null && root["success"].Value<bool>() == true;
			if (needAuth == true)
			{
				throw new InvalidSteamRequestException("Steam session requires re-authentication");
			}
			if (success == false)
			{
				string msg = root["message"] != null ? root["message"].Value<string>() : "Failed to fetch confirmations";
				throw new InvalidSteamRequestException(msg);
			}

			List<Confirmation> trades = new List<Confirmation>();
			JArray confArray = root["conf"] as JArray;
			if (confArray != null)
			{
				DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
				foreach (JToken item in confArray)
				{
					Confirmation trade = new Confirmation();
					trade.Id = item["id"] != null ? item["id"].Value<string>() : string.Empty;
					trade.Key = item["nonce"] != null ? item["nonce"].Value<string>() : string.Empty;
					trade.Image = item["icon"] != null ? item["icon"].Value<string>() : string.Empty;

					string headline = item["headline"] != null ? item["headline"].Value<string>() : null;
					string typeName = item["type_name"] != null ? item["type_name"].Value<string>() : null;
					trade.Details = string.IsNullOrEmpty(headline) == false ? headline : (typeName ?? string.Empty);

					JArray summary = item["summary"] as JArray;
					if (summary != null && summary.Count > 0)
					{
						List<string> lines = new List<string>();
						foreach (JToken s in summary)
						{
							string text = s.Value<string>();
							if (string.IsNullOrEmpty(text) == false)
							{
								lines.Add(text);
							}
						}
						trade.Traded = string.Join(" / ", lines.ToArray());
					}
					else
					{
						trade.Traded = string.Empty;
					}

					if (item["creation_time"] != null)
					{
						try
						{
							long unix = item["creation_time"].Value<long>();
							trade.When = epoch.AddSeconds(unix).ToLocalTime().ToString("g");
						}
						catch (Exception)
						{
							trade.When = string.Empty;
						}
					}
					else
					{
						trade.When = string.Empty;
					}

					trades.Add(trade);
				}
			}

			return trades;
		}

		/// <summary>
		/// Get the current trade Confirmations via mobileconf/getlist JSON endpoint
		/// </summary>
		/// <returns>list of Confirmation objects</returns>
		public List<Confirmation> GetConfirmations()
		{
			EnsureValidAccessToken();

			if (this.Authenticator.ServerTimeDiff == 0)
			{
				try
				{
					this.Authenticator.Sync();
				}
				catch (Exception)
				{
				}
			}

			long servertime = (SteamAuthenticator.CurrentTime + this.Authenticator.ServerTimeDiff) / 1000L;

			var jids = JObject.Parse(this.Authenticator.SteamData).SelectToken("identity_secret");
			string ids = (jids != null ? jids.Value<string>() : string.Empty);

			var timehash = CreateTimeHash(servertime, "conf", ids);

			var data = new NameValueCollection();
			data.Add("p", this.Authenticator.DeviceId);
			data.Add("a", this.Session.SteamId);
			data.Add("k", timehash);
			data.Add("t", servertime.ToString());
			data.Add("m", "react");
			data.Add("tag", "conf");

			string json = GetString(COMMUNITY_BASE + "/mobileconf/getlist", "GET", data);
			List<Confirmation> trades = ParseConfirmationsJson(json);

			if (this.Session.Confirmations != null)
			{
				lock (this.Session.Confirmations)
				{
					if (this.Session.Confirmations.Ids == null)
					{
						this.Session.Confirmations.Ids = new List<string>();
					}
					foreach (var conf in trades)
					{
						conf.IsNew = (this.Session.Confirmations.Ids.Contains(conf.Id) == false);
						if (conf.IsNew == true)
						{
							this.Session.Confirmations.Ids.Add(conf.Id);
						}
					}
					var newIds = trades.Select(t => t.Id).ToList();
					foreach (var confId in this.Session.Confirmations.Ids.ToList())
					{
						if (newIds.Contains(confId) == false)
						{
							this.Session.Confirmations.Ids.Remove(confId);
						}
					}
				}
			}

			return trades;
		}

		/// <summary>
		/// Get details for an individual Confirmation
		/// </summary>
		/// <param name="trade">trade Confirmation</param>
		/// <returns>html string of details</returns>
		public string GetConfirmationDetails(Confirmation trade)
		{
			EnsureValidAccessToken();

			long servertime = (SteamAuthenticator.CurrentTime + this.Authenticator.ServerTimeDiff) / 1000L;
			var jids = JObject.Parse(this.Authenticator.SteamData).SelectToken("identity_secret");
			string ids = (jids != null ? jids.Value<string>() : string.Empty);
			string tag = "details" + trade.Id;
			string timehash = CreateTimeHash(servertime, tag, ids);

			var data = new NameValueCollection();
			data.Add("p", this.Authenticator.DeviceId);
			data.Add("a", this.Session.SteamId);
			data.Add("k", timehash);
			data.Add("t", servertime.ToString());
			data.Add("m", "react");
			data.Add("tag", tag);

			try
			{
				string url = COMMUNITY_BASE + "/mobileconf/details/" + trade.Id;
				string response = this.GetString(url, "GET", data);
				if (string.IsNullOrEmpty(response) == false && response.IndexOf("success") != -1)
				{
					JObject json = JObject.Parse(response);
					JToken successToken = json.SelectToken("success");
					JToken htmlToken = json.SelectToken("html");
					if (successToken != null && successToken.Value<bool>() == true && htmlToken != null)
					{
						string innerHtml = htmlToken.Value<string>();
						if (string.IsNullOrEmpty(innerHtml) == false)
						{
							return "<html><head><meta charset=\"utf-8\"/><style>body{font-family:'Segoe UI',sans-serif;font-size:12px;background:#fff;color:#222;margin:8px;}</style></head><body>"
								+ innerHtml
								+ "</body></html>";
						}
					}
				}
			}
			catch (Exception)
			{
				// Fall through to summary card
			}

			string detailsEsc = HttpUtility.HtmlEncode(trade.Details ?? string.Empty);
			string tradedEsc = HttpUtility.HtmlEncode(trade.Traded ?? string.Empty);
			string whenEsc = HttpUtility.HtmlEncode(trade.When ?? string.Empty);
			return "<html><head><meta charset=\"utf-8\"/><style>body{font-family:'Segoe UI',sans-serif;font-size:12px;background:#fff;color:#222;margin:8px;}h3{margin:0 0 6px 0;}p{margin:4px 0;}</style></head><body>"
				+ "<h3>" + detailsEsc + "</h3>"
				+ "<p>" + tradedEsc + "</p>"
				+ "<p style=\"color:#666;\">" + whenEsc + "</p>"
				+ "</body></html>";
		}

		/// <summary>
		/// Confirm or reject a specific trade confirmation
		/// </summary>
		/// <param name="id">id of trade</param>
		/// <param name="key">key for trade</param>
		/// <param name="accept">true to accept, false to reject</param>
		/// <returns>true if successful</returns>
		public bool ConfirmTrade(string id, string key, bool accept)
		{
			if (this.IsLoggedIn() == false)
			{
				return false;
			}

			try
			{
				EnsureValidAccessToken();
			}
			catch (Exception ex)
			{
				this.Error = ex.Message;
				return false;
			}

			long servertime = (SteamAuthenticator.CurrentTime + this.Authenticator.ServerTimeDiff) / 1000L;

			var jids = JObject.Parse(this.Authenticator.SteamData).SelectToken("identity_secret");
			string ids = (jids != null ? jids.Value<string>() : string.Empty);
			string tag = accept ? "accept" : "reject";
			var timehash = CreateTimeHash(servertime, tag, ids);

			var data = new NameValueCollection();
			data.Add("op", accept ? "allow" : "cancel");
			data.Add("p", this.Authenticator.DeviceId);
			data.Add("a", this.Session.SteamId);
			data.Add("k", timehash);
			data.Add("t", servertime.ToString());
			data.Add("m", "react");
			data.Add("tag", tag);
			data.Add("cid", id);
			data.Add("ck", key);

			try
			{
				string response = GetString(COMMUNITY_BASE + "/mobileconf/ajaxop", "GET", data);
				if (string.IsNullOrEmpty(response) == true)
				{
					this.Error = "Blank response";
					return false;
				}

				var success = JObject.Parse(response).SelectToken("success");
				if (success == null || success.Value<bool>() == false)
				{
					this.Error = "Failed";
					return false;
				}

				if (this.Session.Confirmations != null)
				{
					lock (this.Session.Confirmations)
					{
						if (this.Session.Confirmations.Ids != null && this.Session.Confirmations.Ids.Contains(id) == true)
						{
							this.Session.Confirmations.Ids.Remove(id);
						}
					}
				}

				return true;
			}
			catch (InvalidSteamRequestException ex)
			{
#if DEBUG
				this.Error = ex.Message + Environment.NewLine + ex.StackTrace;
#else
				this.Error = ex.Message;
#endif
				return false;
			}
		}

		/// <summary>
		/// Create the hash needed for the confirmations query string
		/// </summary>
		/// <param name="time">current time</param>
		/// <param name="tag">tag</param>
		/// <param name="secret">identity secret</param>
		/// <returns>hash string</returns>
		private static string CreateTimeHash(long time, string tag, string secret)
		{
			byte[] b64secret = Convert.FromBase64String(secret);

			int bufferSize = 8;
			if (string.IsNullOrEmpty(tag) == false)
			{
				bufferSize += Math.Min(32, tag.Length);
			}
			byte[] buffer = new byte[bufferSize];

			byte[] timeArray = BitConverter.GetBytes(time);
			if (BitConverter.IsLittleEndian)
			{
				Array.Reverse(timeArray);
			}
			Array.Copy(timeArray, buffer, 8);
			if (string.IsNullOrEmpty(tag) == false)
			{
				Array.Copy(Encoding.UTF8.GetBytes(tag), 0, buffer, 8, bufferSize - 8);
			}

			using (HMACSHA1 hmac = new HMACSHA1(b64secret, true))
			{
				byte[] hash = hmac.ComputeHash(buffer);
				return Convert.ToBase64String(hash, Base64FormattingOptions.None);
			}
		}

		#region Web Request

		/// <summary>
		/// Execute a request against api.steampowered.com IAuthenticationService
		/// </summary>
		private AuthApiResponse AuthApiRequest(string url, string method, NameValueCollection data)
		{
			string query = (data == null ? string.Empty : string.Join("&", Array.ConvertAll(data.AllKeys, key => string.Format("{0}={1}", HttpUtility.UrlEncode(key), HttpUtility.UrlEncode(data[key])))));
			if (string.Compare(method, "GET", true) == 0 && string.IsNullOrEmpty(query) == false)
			{
				url += (url.IndexOf("?") == -1 ? "?" : "&") + query;
			}

			HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
			request.Method = method;
			request.Accept = "application/json, text/plain, */*";
			request.ServicePoint.Expect100Continue = false;
			request.UserAgent = AUTH_USERAGENT;
			request.AutomaticDecompression = DecompressionMethods.Deflate | DecompressionMethods.GZip;
			request.Headers.Add(HttpRequestHeader.Cookie, MOBILE_AUTH_COOKIE_HEADER);

			if (string.Compare(method, "POST", true) == 0)
			{
				byte[] bodyBytes = Encoding.UTF8.GetBytes(query);
				request.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
				request.ContentLength = bodyBytes.Length;

				using (Stream reqStream = request.GetRequestStream())
				{
					reqStream.Write(bodyBytes, 0, bodyBytes.Length);
				}
			}

			try
			{
				using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
				{
					AuthApiResponse result = new AuthApiResponse();
					result.EResult = 0;

					string eresultHeader = response.Headers["x-eresult"];
					if (string.IsNullOrEmpty(eresultHeader) == false)
					{
						int parsed;
						if (int.TryParse(eresultHeader, out parsed) == true)
						{
							result.EResult = parsed;
						}
					}
					else if (response.StatusCode == HttpStatusCode.OK)
					{
						result.EResult = 1;
					}

					result.ErrorMessage = response.Headers["x-error_message"];

					using (MemoryStream ms = new MemoryStream())
					{
						byte[] buffer = new byte[4096];
						int read;
						using (Stream respStream = response.GetResponseStream())
						{
							while ((read = respStream.Read(buffer, 0, buffer.Length)) > 0)
							{
								ms.Write(buffer, 0, read);
							}
						}
						result.Body = Encoding.UTF8.GetString(ms.ToArray());
					}

					// Log redacted metadata only (never log passwords or tokens)
					Logger.Info("{0}\t{1}\tEResult={2}", method, StripQuery(url), result.EResult);
					return result;
				}
			}
			catch (Exception ex)
			{
				Logger.Error(ex, "{0}\t{1}", method, StripQuery(url));
				throw;
			}
		}

		/// <summary>
		/// Get binary data web request
		/// </summary>
		public byte[] GetData(string url, string method = null, NameValueCollection formdata = null, NameValueCollection headers = null)
		{
			return Request(url, method ?? "GET", formdata, headers);
		}

		/// <summary>
		/// Get string from web request
		/// </summary>
		public string GetString(string url, string method = null, NameValueCollection formdata = null, NameValueCollection headers = null)
		{
			byte[] data = Request(url, method ?? "GET", formdata, headers);
			if (data == null || data.Length == 0)
			{
				return string.Empty;
			}
			else
			{
				return Encoding.UTF8.GetString(data);
			}
		}

		/// <summary>
		/// Make a request to Steam URL
		/// </summary>
		protected byte[] Request(string url, string method, NameValueCollection data, NameValueCollection headers)
		{
			lock (this)
			{
				string query = (data == null ? string.Empty : string.Join("&", Array.ConvertAll(data.AllKeys, key => string.Format("{0}={1}", HttpUtility.UrlEncode(key), HttpUtility.UrlEncode(data[key])))));
				if (string.Compare(method, "GET", true) == 0 && string.IsNullOrEmpty(query) == false)
				{
					url += (url.IndexOf("?") == -1 ? "?" : "&") + query;
				}

				HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
				request.Method = method;
				request.Accept = "text/javascript, text/html, application/xml, text/xml, */*";
				request.ServicePoint.Expect100Continue = false;
				request.UserAgent = USERAGENT;
				request.AutomaticDecompression = DecompressionMethods.Deflate | DecompressionMethods.GZip;
				request.Referer = COMMUNITY_BASE;
				if (headers != null)
				{
					request.Headers.Add(headers);
				}

				request.CookieContainer = this.Session.Cookies;

				if (string.Compare(method, "POST", true) == 0)
				{
					byte[] bodyBytes = Encoding.UTF8.GetBytes(query);
					request.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
					request.ContentLength = bodyBytes.Length;

					using (Stream reqStream = request.GetRequestStream())
					{
						reqStream.Write(bodyBytes, 0, bodyBytes.Length);
					}
				}

				try
				{
					using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
					{
						LogRequest(method, url, response.StatusCode.ToString() + " " + response.StatusDescription);

						if (response.StatusCode != HttpStatusCode.OK)
						{
							throw new InvalidSteamRequestException(string.Format("{0}: {1}", (int)response.StatusCode, response.StatusDescription));
						}

						using (MemoryStream ms = new MemoryStream())
						{
							byte[] buffer = new byte[4096];
							int read;
							using (Stream respStream = response.GetResponseStream())
							{
								while ((read = respStream.Read(buffer, 0, 4096)) > 0)
								{
									ms.Write(buffer, 0, read);
								}
							}

							return ms.ToArray();
						}
					}
				}
				catch (Exception ex)
				{
					LogException(method, url, ex);

					if (ex is WebException && ((WebException)ex).Response != null && ((HttpWebResponse)((WebException)ex).Response).StatusCode == HttpStatusCode.Forbidden)
					{
						throw new UnauthorisedSteamRequestException(ex);
					}
					throw new InvalidSteamRequestException(ex.Message, ex);
				}
			}
		}

		private static string StripQuery(string url)
		{
			if (string.IsNullOrEmpty(url) == true)
			{
				return string.Empty;
			}
			int idx = url.IndexOf('?');
			return idx >= 0 ? url.Substring(0, idx) : url;
		}

		/// <summary>
		/// Log an exception from a Request (without sensitive cookies/tokens/passwords)
		/// </summary>
		private static void LogException(string method, string url, Exception ex)
		{
			Logger.Error(ex, "{0}\t{1}", method, StripQuery(url));
		}

		/// <summary>
		/// Log a normal response (without sensitive cookies/tokens/passwords)
		/// </summary>
		private static void LogRequest(string method, string url, string status)
		{
			Logger.Info("{0}\t{1}\t{2}", method, StripQuery(url), status);
		}

		#endregion

		/// <summary>
		/// Convert a hex string into a byte array. E.g. "001f406a" -> byte[] {0x00, 0x1f, 0x40, 0x6a}
		/// </summary>
		private static byte[] StringToByteArray(string hex)
		{
			int len = hex.Length;
			byte[] bytes = new byte[len / 2];
			for (int i = 0; i < len; i += 2)
			{
				bytes[i / 2] = Convert.ToByte(hex.Substring(i, 2), 16);
			}
			return bytes;
		}

		/// <summary>
		/// Convert a byte array into a ascii hex string
		/// </summary>
		private static string ByteArrayToString(byte[] bytes)
		{
			return BitConverter.ToString(bytes).Replace("-", string.Empty);
		}

		/// <summary>
		/// Our custom exception for the internal Http Request
		/// </summary>
		public class InvalidSteamRequestException : ApplicationException
		{
			public InvalidSteamRequestException(string msg = null, Exception ex = null) : base(msg, ex) { }
		}

		public class UnauthorisedSteamRequestException : InvalidSteamRequestException
		{
			public UnauthorisedSteamRequestException(Exception ex = null) : base("Unauthorised", ex) { }
		}
	}
}
