/*
 * Copyright (C) 2013 Colin Mackie.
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
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Resources;
using System.Runtime.CompilerServices;

using NLog;
using NLog.Config;
using NLog.Targets;

using WinAuth.Resources;

namespace WinAuth
{
	/// <summary>
	/// Class that launches the main form
	/// </summary>
	static class WinAuthMain
	{
    /// <summary>
    /// Name of this application used for %USEPATH%\[name] folder
    /// </summary>
    public const string APPLICATION_NAME = "WinAuth";

    /// <summary>
    /// Window title for this application
    /// </summary>
    public const string APPLICATION_TITLE = "WinAuth";

    /// <summary>
    /// Winuath email address used as sender to backup emails
    /// </summary>
    public const string WINAUTHBACKUP_EMAIL = "winauth@gmail.com";

    /// <summary>
    /// URL to get latest information
    /// </summary>
#if BETA
		public const string WINAUTH_UPDATE_URL = "https://raw.githubusercontent.com/1234205a/winauth-reborn/master/docs/current-version.xml";
#else
    public const string WINAUTH_UPDATE_URL = "https://raw.githubusercontent.com/1234205a/winauth-reborn/master/docs/current-version.xml";
#endif

		/// <summary>
		/// Set of inbuilt icons and authenticator types
		/// </summary>
		public static List<Tuple<string, string>> AUTHENTICATOR_ICONS = new List<Tuple<string, string>>
		{
			{new Tuple<string,string>("WinAuth", "WinAuthIcon.png")},
			{new Tuple<string,string>("+AI 服务", "Pack_chatgpt.png")},
			{new Tuple<string,string>("ChatGPT", "Pack_chatgpt.png")},
			{new Tuple<string,string>("OpenAI", "Pack_openai.png")},
			{new Tuple<string,string>("Claude", "Pack_claude_ai.png")},
			{new Tuple<string,string>("Gemini", "Pack_google_gemini.png")},
			{new Tuple<string,string>("DeepSeek", "Pack_deepseek.png")},
			{new Tuple<string,string>("+社交与通讯", "Pack_wechat.png")},
			{new Tuple<string,string>("微信 WeChat", "Pack_wechat.png")},
			{new Tuple<string,string>("QQ", "Pack_qq.png")},
			{new Tuple<string,string>("哔哩哔哩 Bilibili", "Pack_bilibili.png")},
			{new Tuple<string,string>("微博 Weibo", "Pack_weibo.png")},
			{new Tuple<string,string>("X (Twitter)", "Pack_x.png")},
			{new Tuple<string,string>("Discord", "Pack_discord.png")},
			{new Tuple<string,string>("Telegram", "Pack_telegram.png")},
			{new Tuple<string,string>("Reddit", "Pack_reddit.png")},
			{new Tuple<string,string>("Instagram", "Pack_instagram.png")},
			{new Tuple<string,string>("Facebook", "Pack_facebook.png")},
			{new Tuple<string,string>("TikTok", "Pack_tiktok.png")},
			{new Tuple<string,string>("YouTube", "Pack_youtube.png")},
			{new Tuple<string,string>("Twitch", "Pack_twitch.png")},
			{new Tuple<string,string>("WhatsApp", "Pack_whatsapp.png")},
			{new Tuple<string,string>("LinkedIn", "Pack_linkedin.png")},
			{new Tuple<string,string>("Bluesky", "Pack_bluesky.png")},
			{new Tuple<string,string>("Mastodon", "Pack_mastodon.png")},
			{new Tuple<string,string>("+游戏平台", "Pack_steam.png")},
			{new Tuple<string,string>("Steam", "Pack_steam.png")},
			{new Tuple<string,string>("Epic Games", "Pack_epic_games.png")},
			{new Tuple<string,string>("PlayStation", "Pack_playstation.png")},
			{new Tuple<string,string>("Xbox", "Pack_xbox.png")},
			{new Tuple<string,string>("Nintendo Switch", "Pack_nintendo_switch.png")},
			{new Tuple<string,string>("Riot Games", "Pack_riot.png")},
			{new Tuple<string,string>("Roblox", "Pack_roblox.png")},
			{new Tuple<string,string>("Minecraft", "Pack_minecraft.png")},
			{new Tuple<string,string>("原神 Genshin", "Pack_genshin_impact_icon.png")},
			{new Tuple<string,string>("s_game", string.Empty)},
			{new Tuple<string,string>("Battle.Net (战网)", "BattleNetAuthenticatorIcon.png")},
			{new Tuple<string,string>("魔兽世界 WoW", "WarcraftIcon.png")},
			{new Tuple<string,string>("暗黑破坏神 III", "DiabloIcon.png")},
			{new Tuple<string,string>("激战 2 Guild Wars 2", "GuildWarsAuthenticatorIcon.png")},
			{new Tuple<string,string>("EA", "EAIcon.png")},
			{new Tuple<string,string>("Origin", "OriginIcon.png")},
			{new Tuple<string,string>("SWTOR", "Swtor.png")},
			{new Tuple<string,string>("+云服务与开发", "Pack_github.png")},
			{new Tuple<string,string>("GitHub", "Pack_github.png")},
			{new Tuple<string,string>("GitLab", "Pack_gitlab.png")},
			{new Tuple<string,string>("Gitea", "Pack_gitea.png")},
			{new Tuple<string,string>("Cloudflare", "Pack_cloudflare.png")},
			{new Tuple<string,string>("AWS", "Pack_aws.png")},
			{new Tuple<string,string>("Google", "Pack_google.png")},
			{new Tuple<string,string>("Gmail", "Pack_gmail.png")},
			{new Tuple<string,string>("Microsoft", "Pack_microsoft.png")},
			{new Tuple<string,string>("Apple", "Pack_apple.png")},
			{new Tuple<string,string>("Oracle Cloud", "Pack_oracle.png")},
			{new Tuple<string,string>("阿里云 Aliyun", "Pack_aliyun.png")},
			{new Tuple<string,string>("Tailscale", "Pack_tailscale.png")},
			{new Tuple<string,string>("DigitalOcean", "Pack_digital_ocean.png")},
			{new Tuple<string,string>("Docker", "Pack_docker.png")},
			{new Tuple<string,string>("npm", "Pack_npm.png")},
			{new Tuple<string,string>("Proton Mail", "Pack_proton_mail.png")},
			{new Tuple<string,string>("Proton Pass", "Pack_proton_pass.png")},
			{new Tuple<string,string>("Vercel", "Pack_vercel.png")},
			{new Tuple<string,string>("Netlify", "Pack_netlify.png")},
			{new Tuple<string,string>("Supabase", "Pack_supabase.png")},
			{new Tuple<string,string>("n8n", "Pack_n8n.png")},
			{new Tuple<string,string>("+自托管与工具", "Pack_bitwarden.png")},
			{new Tuple<string,string>("Bitwarden", "Pack_bitwarden.png")},
			{new Tuple<string,string>("Vaultwarden", "Pack_vaultwarden.png")},
			{new Tuple<string,string>("1Password", "Pack_1password.png")},
			{new Tuple<string,string>("群晖 Synology", "Pack_synology.png")},
			{new Tuple<string,string>("Home Assistant", "Pack_home_assistant.png")},
			{new Tuple<string,string>("Proxmox", "Pack_proxmox.png")},
			{new Tuple<string,string>("TrueNAS", "Pack_truenas.png")},
			{new Tuple<string,string>("Unraid", "Pack_unraid.png")},
			{new Tuple<string,string>("OpenWrt", "Pack_openwrt.png")},
			{new Tuple<string,string>("MikroTik", "Pack_mikrotik.png")},
			{new Tuple<string,string>("WireGuard", "Pack_wireguard.png")},
			{new Tuple<string,string>("AdGuard Home", "Pack_adguard_home.png")},
			{new Tuple<string,string>("Plex", "Pack_plex.png")},
			{new Tuple<string,string>("Jellyfin", "Pack_jellyfin.png")},
			{new Tuple<string,string>("Grafana", "Pack_grafana.png")},
			{new Tuple<string,string>("Portainer", "Pack_portainer.png")},
			{new Tuple<string,string>("Nextcloud", "Pack_nextcloud.png")},
			{new Tuple<string,string>("Notion", "Pack_notion.png")},
			{new Tuple<string,string>("Figma", "Pack_figma.png")},
			{new Tuple<string,string>("Adobe", "Pack_adobe.png")},
			{new Tuple<string,string>("Dropbox", "Pack_dropbox.png")},
			{new Tuple<string,string>("+购物与支付", "Pack_amazon.png")},
			{new Tuple<string,string>("Amazon", "Pack_amazon.png")},
			{new Tuple<string,string>("PayPal", "Pack_paypal.png")},
			{new Tuple<string,string>("Stripe", "Pack_stripe.png")},
			{new Tuple<string,string>("eBay", "Pack_ebay.png")},
			{new Tuple<string,string>("AliExpress", "Pack_aliexpress.png")},
			{new Tuple<string,string>("Wise", "Pack_wise_moneytransfer.png")},
			{new Tuple<string,string>("Etsy", "Pack_etsy.png")},
			{new Tuple<string,string>("British Airways", "Pack_british_airways.png")},

			{new Tuple<string,string>("+加密货币", "BitcoinIcon.png")},
			{new Tuple<string,string>("Bitcoin", "BitcoinIcon.png")},
			{new Tuple<string,string>("Bitcoin Gold", "BitcoinGoldIcon.png")},
			{new Tuple<string,string>("Bitcoin Euro", "BitcoinEuroIcon.png")},
			{new Tuple<string,string>("Litecoin", "LitecoinIcon.png")},
			{new Tuple<string,string>("Dogecoin", "DogeIcon.png")},

			{new Tuple<string,string>("+其他经典图标", "TwitterIcon.png")},
			{new Tuple<string,string>("Twitter (蓝鸟)", "TwitterIcon.png")},
			{new Tuple<string,string>("Chrome", "ChromeIcon.png")},
			{new Tuple<string,string>("Android", "AndroidIcon.png")},
			{new Tuple<string,string>("Windows 7", "Windows7Icon.png")},
			{new Tuple<string,string>("Windows 11", "Windows8Icon.png")},
			{new Tuple<string,string>("Okta", "OktaVerifyAuthenticatorIcon.png")},
			{new Tuple<string,string>("BitBucket", "BitBucketIcon.png")},
			{new Tuple<string,string>("LastPass", "LastPassIcon.png")},
			{new Tuple<string,string>("Evernote", "EvernoteIcon.png")},
			{new Tuple<string,string>("WordPress", "WordpressIcon.png")},
			{new Tuple<string,string>("Yahoo", "YahooIcon.png")},
			{new Tuple<string,string>("Tumblr", "TumblrIcon.png")},
			{new Tuple<string,string>("Flickr", "FlickrIcon.png")},
			{new Tuple<string,string>("TeamViewer", "TeamviewerIcon.png")},
			{new Tuple<string,string>("Itch.io", "ItchIcon.png")},
			{new Tuple<string,string>("KickStarter", "KickStarterIcon.png")},
			{new Tuple<string,string>("IFTTT", "IFTTTIcon.png")},
			{new Tuple<string,string>("Name.com", "NameIcon.png")},
			{new Tuple<string,string>("DreamHost", "DreamhostIcon.png")},
			{new Tuple<string,string>("UNIMI", "Pack_unimi.png")},
			{new Tuple<string,string>("M-Team", "Pack_mteam.png")}
		};

		public static List<RegisteredAuthenticator> REGISTERED_AUTHENTICATORS = new List<RegisteredAuthenticator>
		{
			new RegisteredAuthenticator {Name="Authenticator", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.RFC6238_TIME, Icon="WinAuthIcon.png"},
			null,
			new RegisteredAuthenticator {Name="Google", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.Google, Icon="GoogleIcon.png"},
			new RegisteredAuthenticator {Name="Microsoft", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.Microsoft, Icon="MicrosoftAuthenticatorIcon.png"},
			new RegisteredAuthenticator {Name="Battle.Net", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.BattleNet, Icon="BattleNetAuthenticatorIcon.png"},
			new RegisteredAuthenticator {Name="Guild Wars 2", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.GuildWars, Icon="GuildWarsAuthenticatorIcon.png"},
			new RegisteredAuthenticator {Name="Glyph / Trion", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.Trion, Icon="GlyphIcon.png"},
			new RegisteredAuthenticator {Name="Steam", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.Steam, Icon="SteamAuthenticatorIcon.png"},
			new RegisteredAuthenticator {Name="Okta Verify", AuthenticatorType=RegisteredAuthenticator.AuthenticatorTypes.OktaVerify, Icon="OktaVerifyAuthenticatorIcon.png"}
		};

		public static ResourceManager StringResources = new ResourceManager(typeof(WinAuth.Resources.strings).FullName, typeof(WinAuth.Resources.strings).Assembly);

		public static ILogger Logger;

		/// <summary>
		/// The main entry point for the application.
		/// </summary>
		[STAThread]
    static void Main()
    {
			try
			{
				// configure Logger
				var config = new LoggingConfiguration();
				//
				var fileTarget = new FileTarget();
				string dir = Path.Combine(System.Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), WinAuthMain.APPLICATION_NAME);
				if (Directory.Exists(dir) == false)
				{
					dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
				}
				fileTarget.FileName = Path.Combine(dir, "winauth.log");
				fileTarget.Layout = @"${longdate} ${assembly-version} ${logger} ${message} ${exception:format=tostring}";
				fileTarget.DeleteOldFileOnStartup = false;
				fileTarget.AutoFlush = true;
				config.AddTarget("file", fileTarget);
				//
				var rule = new LoggingRule("*", LogLevel.Error, fileTarget);
				config.LoggingRules.Add(rule);
				//
				LogManager.Configuration = config;
				Logger = LogManager.GetLogger(APPLICATION_NAME);

				using (var instance = new SingleGlobalInstance(2000))
				{
					if (!System.Diagnostics.Debugger.IsAttached)
					{
						AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
						Application.ThreadException += OnThreadException;
						Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

						try
						{
							main();
						}
						catch (Exception ex)
						{
							LogException(ex);
							throw;
						}
					}
					else
					{
						main();
					}
				}
			}
			catch (TimeoutException)
			{
				// find the window or notify window
				foreach (var process in Process.GetProcesses())
				{
					if (process.ProcessName == APPLICATION_NAME)
					{
						process.Refresh();

						var hwnd = process.MainWindowHandle;
						if (hwnd == (IntPtr)0)
						{
							hwnd = WinAPI.FindWindow(null, APPLICATION_TITLE);
						}

						// send it the open message
						WinAPI.SendMessage(hwnd, WinAPI.WM_USER + 1, 0, (IntPtr)0);
						return;
					}
				}

				// fallback
				MessageBox.Show(string.Format(strings.AlreadyRunning, APPLICATION_NAME), APPLICATION_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
			}
		}

		static void OnThreadException(object sender, System.Threading.ThreadExceptionEventArgs e)
		{
			LogException(e.Exception as Exception);
		}

		static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
		{
			LogException(e.ExceptionObject as Exception);
		}

		public static void LogException(Exception ex, bool silently = false)
		{
			// add catch for unknown application exceptions to try and get closer to bug
			//StringBuilder capture = new StringBuilder(DateTime.Now.ToString("u") + " ");
			//try
			//{
			//	Exception e = ex;
			//	capture.Append(e.Message).Append(Environment.NewLine);
			//	while (e != null)
			//	{
			//		capture.Append(new StackTrace(e, true).ToString()).Append(Environment.NewLine);
			//		e = e.InnerException;
			//	}
			//	//
			//	LogMessage(capture.ToString());
			//}
			//catch (Exception) { }

			try
			{
				Logger.Error(ex);

				if (silently == false)
				{
					ExceptionForm report = new ExceptionForm();
					report.ErrorException = ex;
					report.TopMost = true;
					if (_form != null && _form.Config != null)
					{
						report.Config = _form.Config;
					}
					if (report.ShowDialog() == DialogResult.Cancel)
					{
						Process.GetCurrentProcess().Kill();
					}
				}
			}
			catch (Exception) { }
		}

		/// <summary>
		/// Log a message into the winauth.log file
		/// </summary>
		/// <param name="msg">messagae to be logged</param>
		public static void LogMessage(string msg)
		{
			if (string.IsNullOrEmpty(msg) == true)
			{
				return;
			}

			Logger.Info(msg);
		}

		private static WinAuthForm _form;

		private static void main()
		{
#if NETFX_45
			// Fix #226: set to use TLS1.2
			try
			{
				ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
			}
			catch (Exception)
			{
				// not 4.5 installed - we could prompt, but not for now
			}
#endif

			// Issue #53: set a default culture
			if (System.Threading.Thread.CurrentThread.CurrentCulture == null || System.Threading.Thread.CurrentThread.CurrentUICulture == null)
			{
				CultureInfo ci = new CultureInfo("en"); // or en-US, en-GB
				System.Threading.Thread.CurrentThread.CurrentCulture = ci;
				System.Threading.Thread.CurrentThread.CurrentUICulture = ci;
			}

			strings.Culture = System.Threading.Thread.CurrentThread.CurrentUICulture;

			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);

			_form = new WinAuthForm();
			Application.Run(_form);
		}
  }
}
