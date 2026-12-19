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
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Web;
using System.Windows;
using System.Windows.Forms;

using WinAuth.Resources;

namespace WinAuth
{
  public interface IWinAuthAuthenticatorChangedListener
  {
    void OnWinAuthAuthenticatorChanged(WinAuthAuthenticator sender, WinAuthAuthenticatorChangedEventArgs e);
  }

  /// <summary>
  /// Wrapper for real authenticator data used to save to file with other application information
  /// </summary>
  public class WinAuthAuthenticator : ICloneable
  {
    /// <summary>
    /// Event handler fired when property is changed
    /// </summary>
    public event WinAuthAuthenticatorChangedHandler OnWinAuthAuthenticatorChanged;

    /// <summary>
    /// Unique Id of authenticator saved in config
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Index for authenticator when in sorted list
    /// </summary>
    public int Index { get; set; }

    /// <summary>
    /// Actual authenticator data
    /// </summary>
    public Authenticator AuthenticatorData { get; set; }

    /// <summary>
    /// When this authenticator was created
    /// </summary>
    public DateTime Created { get; set; }

    private string _name;
    private string _skin;
    private bool _autoRefresh;
    private bool _allowCopy;
    private bool _copyOnCode;
    private bool _hideSerial;
    private HotKey _hotkey;

    /// <summary>
    /// Create the authenticator wrapper
    /// </summary>
    public WinAuthAuthenticator()
    {
      Id = Guid.NewGuid();
      Created = DateTime.Now;
      _autoRefresh = true;
    }

    /// <summary>
    /// Clone this authenticator
    /// </summary>
    /// <returns></returns>
    public object Clone()
    {
      WinAuthAuthenticator clone = this.MemberwiseClone() as WinAuthAuthenticator;

      clone.Id = Guid.NewGuid();
      clone.OnWinAuthAuthenticatorChanged = null;
      clone.AuthenticatorData = (this.AuthenticatorData != null ? this.AuthenticatorData.Clone() as Authenticator : null);

      return clone;
    }

    /// <summary>
    /// Mark this authenticator as having changed
    /// </summary>
    public void MarkChanged()
    {
      if (OnWinAuthAuthenticatorChanged != null)
      {
        OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs());
      }
    }

    /// <summary>
    /// Get/set the name of this authenticator
    /// </summary>
    public string Name
    {
      get
      {
        return _name;
      }
      set
      {
        _name = value;
        if (OnWinAuthAuthenticatorChanged != null)
        {
          OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("Name"));
        }
      }
    }

    /// <summary>
    /// Set the skin for the authenticator (used for Icon)
    /// </summary>
    public string Skin
    {
      get
      {
        return _skin;
      }
      set
      {
        _skin = value;
        if (OnWinAuthAuthenticatorChanged != null)
        {
          OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("Skin"));
        }
      }
    }

    /// <summary>
    /// Get/set auto refresh flag
    /// </summary>
    public bool AutoRefresh
    {
      get
      {
        if (this.AuthenticatorData != null && this.AuthenticatorData is HOTPAuthenticator)
        {
          return false;
        }
        else
        {
          return _autoRefresh;
        }
      }
      set
      {
        // HTOP must always be false
        if (this.AuthenticatorData != null && this.AuthenticatorData is HOTPAuthenticator)
        {
          _autoRefresh = false;
        }
        else
        {
          _autoRefresh = value;
        }
        if (OnWinAuthAuthenticatorChanged != null)
        {
          OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("AutoRefresh"));
        }
      }
    }

    /// <summary>
    /// Get/set allow copy flag
    /// </summary>
    public bool AllowCopy
    {
      get
      {
        return _allowCopy;
      }
      set
      {
        _allowCopy = value;
        if (OnWinAuthAuthenticatorChanged != null)
        {
          OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("AllowCopy"));
        }
      }
    }

    /// <summary>
    /// Get/set auto copy flag
    /// </summary>
    public bool CopyOnCode
    {
      get
      {
        return _copyOnCode;
      }
      set
      {
        _copyOnCode = value;
        if (OnWinAuthAuthenticatorChanged != null)
        {
          OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("CopyOnCode"));
        }
      }
    }

    /// <summary>
    /// Get/set hide serial flag
    /// </summary>
    public bool HideSerial
    {
      get
      {
        return _hideSerial;
      }
      set
      {
        _hideSerial = value;
        if (OnWinAuthAuthenticatorChanged != null)
        {
          OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("HideSerial"));
        }
      }
    }

    /// <summary>
    /// Get/set the ketkey
    /// </summary>
    public HotKey HotKey
    {
      get
      {
        //if (this.AuthenticatorData != null && _hotkey != null)
        //{
        //	_hotkey.Advanced = this.AuthenticatorData.Script;
        //}
        return _hotkey;
      }
      set
      {
        _hotkey = value;
        //if (this.AuthenticatorData != null && _hotkey != null)
        //{
        //	AuthenticatorData.Script = _hotkey.Advanced;
        //}
        if (OnWinAuthAuthenticatorChanged != null)
        {
          OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("HotKey"));
        }
      }
    }

    //public HoyKeySequence AutoLogin
    //{
    //	get
    //	{
    //		string script = this.AuthenticatorData.Script;
    //		if (string.IsNullOrEmpty(script) == true)
    //		{
    //			return null;
    //		}

    //		HoyKeySequence hks = new HoyKeySequence();
    //		using (XmlReader xr = XmlReader.Create(new StringReader(script)))
    //		{
    //			hks.ReadXml(xr);
    //		}
    //		return hks;
    //	}
    //	set
    //	{
    //		StringBuilder script = new StringBuilder();
    //		if (value != null)
    //		{
    //			using (XmlWriter xw = XmlWriter.Create(script))
    //			{
    //				value.WriteXmlString(xw);
    //			}
    //		}
    //		this.AuthenticatorData.Script = (script.Length != 0 ? script.ToString() : null);

    //		if (OnWinAuthAuthenticatorChanged != null)
    //		{
    //			OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs());
    //		}
    //	}
    //}

    private static readonly Tuple<string[], string>[] AUTO_ICON_RULES = new Tuple<string[], string>[]
    {
      // AI 服务
      new Tuple<string[], string>(new string[] { "chatgpt" }, "Pack_chatgpt.png"),
      new Tuple<string[], string>(new string[] { "openai" }, "Pack_openai.png"),
      new Tuple<string[], string>(new string[] { "claude", "anthropic" }, "Pack_claude_ai.png"),
      new Tuple<string[], string>(new string[] { "deepseek" }, "Pack_deepseek.png"),
      new Tuple<string[], string>(new string[] { "gemini" }, "Pack_google_gemini.png"),

      // 截图中的具体服务与常用平台（排在通用 google/gmail 之前，避免误判）
      new Tuple<string[], string>(new string[] { "wise" }, "Pack_wise_moneytransfer.png"),
      new Tuple<string[], string>(new string[] { "oracle" }, "Pack_oracle.png"),
      new Tuple<string[], string>(new string[] { "unimi", "milano" }, "Pack_unimi.png"),
      new Tuple<string[], string>(new string[] { "etsy" }, "Pack_etsy.png"),
      new Tuple<string[], string>(new string[] { "m-team", "mteam" }, "Pack_mteam.png"),
      new Tuple<string[], string>(new string[] { "british airways", "ba.com" }, "Pack_british_airways.png"),

      // 游戏平台
      new Tuple<string[], string>(new string[] { "steam" }, "Pack_steam.png"),
      new Tuple<string[], string>(new string[] { "battle.net", "battlenet", "blizzard", "战网", "欧服" }, "BattleNetAuthenticatorIcon.png"),
      new Tuple<string[], string>(new string[] { "epic" }, "Pack_epic_games.png"),
      new Tuple<string[], string>(new string[] { "playstation", "psn" }, "Pack_playstation.png"),
      new Tuple<string[], string>(new string[] { "xbox" }, "Pack_xbox.png"),
      new Tuple<string[], string>(new string[] { "nintendo" }, "Pack_nintendo_switch.png"),
      new Tuple<string[], string>(new string[] { "riot" }, "Pack_riot.png"),
      new Tuple<string[], string>(new string[] { "roblox" }, "Pack_roblox.png"),
      new Tuple<string[], string>(new string[] { "minecraft" }, "Pack_minecraft.png"),
      new Tuple<string[], string>(new string[] { "genshin", "原神", "hoyoverse", "mihoyo" }, "Pack_genshin_impact_icon.png"),

      // 云服务 / 开发
      new Tuple<string[], string>(new string[] { "github" }, "Pack_github.png"),
      new Tuple<string[], string>(new string[] { "gitlab" }, "Pack_gitlab.png"),
      new Tuple<string[], string>(new string[] { "gitea" }, "Pack_gitea.png"),
      new Tuple<string[], string>(new string[] { "cloudflare" }, "Pack_cloudflare.png"),
      new Tuple<string[], string>(new string[] { "aws" }, "Pack_aws.png"),
      new Tuple<string[], string>(new string[] { "aliyun", "阿里云" }, "Pack_aliyun.png"),
      new Tuple<string[], string>(new string[] { "tailscale" }, "Pack_tailscale.png"),
      new Tuple<string[], string>(new string[] { "digitalocean" }, "Pack_digital_ocean.png"),
      new Tuple<string[], string>(new string[] { "docker" }, "Pack_docker.png"),
      new Tuple<string[], string>(new string[] { "npm" }, "Pack_npm.png"),
      new Tuple<string[], string>(new string[] { "vercel" }, "Pack_vercel.png"),
      new Tuple<string[], string>(new string[] { "netlify" }, "Pack_netlify.png"),
      new Tuple<string[], string>(new string[] { "supabase" }, "Pack_supabase.png"),
      new Tuple<string[], string>(new string[] { "n8n" }, "Pack_n8n.png"),

      // 自托管 / 工具
      new Tuple<string[], string>(new string[] { "vaultwarden" }, "Pack_vaultwarden.png"),
      new Tuple<string[], string>(new string[] { "bitwarden" }, "Pack_bitwarden.png"),
      new Tuple<string[], string>(new string[] { "1password" }, "Pack_1password.png"),
      new Tuple<string[], string>(new string[] { "synology", "群晖" }, "Pack_synology.png"),
      new Tuple<string[], string>(new string[] { "home assistant", "homeassistant" }, "Pack_home_assistant.png"),
      new Tuple<string[], string>(new string[] { "proxmox" }, "Pack_proxmox.png"),
      new Tuple<string[], string>(new string[] { "truenas" }, "Pack_truenas.png"),
      new Tuple<string[], string>(new string[] { "unraid" }, "Pack_unraid.png"),
      new Tuple<string[], string>(new string[] { "openwrt" }, "Pack_openwrt.png"),
      new Tuple<string[], string>(new string[] { "mikrotik" }, "Pack_mikrotik.png"),
      new Tuple<string[], string>(new string[] { "wireguard" }, "Pack_wireguard.png"),
      new Tuple<string[], string>(new string[] { "adguard" }, "Pack_adguard_home.png"),
      new Tuple<string[], string>(new string[] { "plex" }, "Pack_plex.png"),
      new Tuple<string[], string>(new string[] { "jellyfin" }, "Pack_jellyfin.png"),
      new Tuple<string[], string>(new string[] { "grafana" }, "Pack_grafana.png"),
      new Tuple<string[], string>(new string[] { "portainer" }, "Pack_portainer.png"),
      new Tuple<string[], string>(new string[] { "nextcloud" }, "Pack_nextcloud.png"),
      new Tuple<string[], string>(new string[] { "notion" }, "Pack_notion.png"),
      new Tuple<string[], string>(new string[] { "figma" }, "Pack_figma.png"),
      new Tuple<string[], string>(new string[] { "adobe" }, "Pack_adobe.png"),
      new Tuple<string[], string>(new string[] { "dropbox" }, "Pack_dropbox.png"),
      new Tuple<string[], string>(new string[] { "proton" }, "Pack_proton_mail.png"),

      // 社交 / 通讯
      new Tuple<string[], string>(new string[] { "discord" }, "Pack_discord.png"),
      new Tuple<string[], string>(new string[] { "telegram" }, "Pack_telegram.png"),
      new Tuple<string[], string>(new string[] { "reddit" }, "Pack_reddit.png"),
      new Tuple<string[], string>(new string[] { "instagram" }, "Pack_instagram.png"),
      new Tuple<string[], string>(new string[] { "facebook" }, "Pack_facebook.png"),
      new Tuple<string[], string>(new string[] { "tiktok" }, "Pack_tiktok.png"),
      new Tuple<string[], string>(new string[] { "youtube" }, "Pack_youtube.png"),
      new Tuple<string[], string>(new string[] { "twitch" }, "Pack_twitch.png"),
      new Tuple<string[], string>(new string[] { "whatsapp" }, "Pack_whatsapp.png"),
      new Tuple<string[], string>(new string[] { "linkedin" }, "Pack_linkedin.png"),
      new Tuple<string[], string>(new string[] { "bluesky" }, "Pack_bluesky.png"),
      new Tuple<string[], string>(new string[] { "mastodon" }, "Pack_mastodon.png"),
      new Tuple<string[], string>(new string[] { "twitter" }, "TwitterIcon.png"),
      new Tuple<string[], string>(new string[] { "wechat", "微信" }, "Pack_wechat.png"),
      new Tuple<string[], string>(new string[] { "bilibili", "哔哩哔哩" }, "Pack_bilibili.png"),
      new Tuple<string[], string>(new string[] { "weibo", "微博" }, "Pack_weibo.png"),

      // 购物 / 支付
      new Tuple<string[], string>(new string[] { "amazon" }, "Pack_amazon.png"),
      new Tuple<string[], string>(new string[] { "paypal" }, "Pack_paypal.png"),
      new Tuple<string[], string>(new string[] { "stripe" }, "Pack_stripe.png"),
      new Tuple<string[], string>(new string[] { "ebay" }, "Pack_ebay.png"),
      new Tuple<string[], string>(new string[] { "aliexpress" }, "Pack_aliexpress.png"),

      // 通用账号（放最后）
      new Tuple<string[], string>(new string[] { "microsoft", "outlook", "live.com", "hotmail" }, "Pack_microsoft.png"),
      new Tuple<string[], string>(new string[] { "apple", "icloud" }, "Pack_apple.png"),
      new Tuple<string[], string>(new string[] { "gmail" }, "Pack_gmail.png"),
      new Tuple<string[], string>(new string[] { "google" }, "Pack_google.png")
    };

    /// <summary>
    /// Resolve a modern brand icon resource filename from the authenticator display name
    /// when the user has not explicitly picked a custom Skin.
    /// </summary>
    public static string ResolveAutoIconByName(string name)
    {
      if (string.IsNullOrEmpty(name) == true)
      {
        return null;
      }

      // 1. Prefer matching the service name before "(" or "（", e.g. "ChatGPT (user@example.com)" -> "ChatGPT"
      string primary = name;
      int p1 = primary.IndexOf('(');
      int p2 = primary.IndexOf('（');
      int cut = -1;
      if (p1 >= 0 && p2 >= 0)
      {
        cut = Math.Min(p1, p2);
      }
      else if (p1 >= 0)
      {
        cut = p1;
      }
      else if (p2 >= 0)
      {
        cut = p2;
      }
      if (cut > 0)
      {
        primary = primary.Substring(0, cut).Trim();
      }

      string primaryLower = primary.ToLowerInvariant();
      foreach (Tuple<string[], string> rule in AUTO_ICON_RULES)
      {
        foreach (string kw in rule.Item1)
        {
          if (primaryLower.IndexOf(kw, StringComparison.Ordinal) >= 0)
          {
            return rule.Item2;
          }
        }
      }

      // 2. Fallback: full name with email domains stripped so "@gmail.com" won't hijack brand icons
      string stripped = System.Text.RegularExpressions.Regex.Replace(name, @"@[^\s\)\）]+", string.Empty).ToLowerInvariant();
      foreach (Tuple<string[], string> rule in AUTO_ICON_RULES)
      {
        foreach (string kw in rule.Item1)
        {
          if (stripped.IndexOf(kw, StringComparison.Ordinal) >= 0)
          {
            return rule.Item2;
          }
        }
      }

      return null;
    }

    public Bitmap Icon
    {
      get
      {
        if (string.IsNullOrEmpty(this.Skin) == false)
        {
          Stream stream;
          if (this.Skin.StartsWith("base64:") == true)
          {
            byte[] bytes = Convert.FromBase64String(this.Skin.Substring(7));
            stream = new MemoryStream(bytes, 0, bytes.Length);
          }
          else
          {
            stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("WinAuth.Resources." + this.Skin);
          }
          if (stream != null)
          {
            return new Bitmap(stream);
          }
        }

        // Auto-match brand icon by display name when Skin is unset
        string autoIconFile = ResolveAutoIconByName(this.Name);
        if (string.IsNullOrEmpty(autoIconFile) == false)
        {
          Stream autoStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("WinAuth.Resources." + autoIconFile);
          if (autoStream != null)
          {
            return new Bitmap(autoStream);
          }
        }

        if (AuthenticatorData == null)
        {
          return null;
        }

        return new Bitmap(Assembly.GetExecutingAssembly().GetManifestResourceStream("WinAuth.Resources." + AuthenticatorData.GetType().Name + "Icon.png"));
      }
      set
      {
        if (value == null)
        {
          this.Skin = null;
          return;
        }

        using (MemoryStream ms = new MemoryStream())
        {
          value.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
          this.Skin = "base64:" + Convert.ToBase64String(ms.ToArray());
        }
      }
    }

    public string CurrentCode
    {
      get
      {
        if (this.AuthenticatorData == null)
        {
          return null;
        }

        string code = this.AuthenticatorData.CurrentCode;

        if (this.AuthenticatorData is HOTPAuthenticator)
        {
          if (OnWinAuthAuthenticatorChanged != null)
          {
            OnWinAuthAuthenticatorChanged(this, new WinAuthAuthenticatorChangedEventArgs("HOTP", this.AuthenticatorData));
          }
        }

        return code;
      }
    }

    /// <summary>
    /// Sync the current authenticator's time with its server
    /// </summary>
    public void Sync()
    {
      if (AuthenticatorData != null)
      {
        try
        {
          AuthenticatorData.Sync();
        }
        catch (EncryptedSecretDataException)
        {
          // reset lastsync to force sync on next decryption
        }
      }
    }

    /// <summary>
    /// Copy the current code to the clipboard
    /// </summary>
    public void CopyCodeToClipboard(Form form, string code = null, bool showError = false)
    {
      if (code == null)
      {
        code = this.CurrentCode;
      }

      bool clipRetry = false;
      do
      {
        bool failed = false;
        // check if the clipboard is locked
        IntPtr hWnd = WinAPI.GetOpenClipboardWindow();
        if (hWnd != IntPtr.Zero)
        {
          int len = WinAPI.GetWindowTextLength(hWnd);
          if (len == 0)
          {
            WinAuthMain.LogException(new ApplicationException("Clipboard in use by another process"));
          }
          else
          {
            StringBuilder sb = new StringBuilder(len + 1);
            WinAPI.GetWindowText(hWnd, sb, sb.Capacity);
            WinAuthMain.LogException(new ApplicationException("Clipboard in use by '" + sb.ToString() + "'"));
          }

          failed = true;
        }
        else
        {
          // Issue#170: can still get error copying even though it works, so just increase retries and ignore error
          try
          {
            Clipboard.Clear();

            // add delay for clip error
            System.Threading.Thread.Sleep(100);

            Clipboard.SetDataObject(code, true, 4, 250);
          }
          catch (ExternalException)
          {
          }
        }

        if (failed == true && showError == true)
        {
          // only show an error the first time
          clipRetry = (MessageBox.Show(form, strings.ClipboardInUse,
              WinAuthMain.APPLICATION_NAME,
              MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes);
        }
      }
      while (clipRetry == true);
    }

    public bool ReadXml(XmlReader reader, string password)
    {
      bool changed = false;

      Guid id;
#if NETFX_4
      if (Guid.TryParse(reader.GetAttribute("id"), out id) == true)
      {
        Id = id;
      }
#endif
#if NETFX_3
			try
			{
				id = new Guid(reader.GetAttribute("id"));
				Id = id;
			}
			catch (Exception) { }
#endif

      string authenticatorType = reader.GetAttribute("type");
      if (string.IsNullOrEmpty(authenticatorType) == false)
      {
        Type type = typeof(Authenticator).Assembly.GetType(authenticatorType, false, true);
        this.AuthenticatorData = Activator.CreateInstance(type) as Authenticator;
      }

      //string encrypted = reader.GetAttribute("encrypted");
      //if (string.IsNullOrEmpty(encrypted) == false)
      //{
      //	// read the encrypted text from the node
      //	string data = reader.ReadElementContentAsString();
      //	// decrypt
      //	Authenticator.PasswordTypes passwordType;
      //	data = Authenticator.DecryptSequence(data, encrypted, password, out passwordType);

      //	using (MemoryStream ms = new MemoryStream(Authenticator.StringToByteArray(data)))
      //	{
      //		reader = XmlReader.Create(ms);
      //		ReadXml(reader, password);
      //	}
      //	this.PasswordType = passwordType;
      //	this.Password = password;

      //	return;
      //}

      reader.MoveToContent();

      if (reader.IsEmptyElement)
      {
        reader.Read();
        return changed;
      }

      reader.Read();
      while (reader.EOF == false)
      {
        if (reader.IsStartElement())
        {
          switch (reader.Name)
          {
            case "name":
              Name = reader.ReadElementContentAsString();
              break;

            case "created":
              long t = reader.ReadElementContentAsLong();
              t += Convert.ToInt64(new TimeSpan(new DateTime(1970, 1, 1).Ticks).TotalMilliseconds);
              t *= TimeSpan.TicksPerMillisecond;
              Created = new DateTime(t).ToLocalTime();
              break;

            case "autorefresh":
              _autoRefresh = reader.ReadElementContentAsBoolean();
              break;

            case "allowcopy":
              _allowCopy = reader.ReadElementContentAsBoolean();
              break;

            case "copyoncode":
              _copyOnCode = reader.ReadElementContentAsBoolean();
              break;

            case "hideserial":
              _hideSerial = reader.ReadElementContentAsBoolean();
              break;

            case "skin":
              _skin = reader.ReadElementContentAsString();
              break;

            case "hotkey":
              _hotkey = new WinAuth.HotKey();
              _hotkey.ReadXml(reader);
              break;

            case "authenticatordata":
              try
              {
                // we don't pass the password as they are locked till clicked
                changed = this.AuthenticatorData.ReadXml(reader) || changed;
              }
              catch (EncryptedSecretDataException)
              {
                // no action needed
              }
              catch (BadPasswordException)
              {
                // no action needed
              }
              break;

            // v2
            case "authenticator":
              this.AuthenticatorData = Authenticator.ReadXmlv2(reader, password);
              break;
            // v2
            case "autologin":
              var hks = new HoyKeySequence();
              hks.ReadXml(reader, password);
              break;
            // v2
            case "servertimediff":
              this.AuthenticatorData.ServerTimeDiff = reader.ReadElementContentAsLong();
              break;


            default:
              reader.Skip();
              break;
          }
        }
        else
        {
          reader.Read();
          break;
        }
      }

      return changed;
    }

    /// <summary>
    /// Write the data as xml into an XmlWriter
    /// </summary>
    /// <param name="writer">XmlWriter to write config</param>
    public void WriteXmlString(XmlWriter writer)
    {
      writer.WriteStartElement(typeof(WinAuthAuthenticator).Name);
      writer.WriteAttributeString("id", this.Id.ToString());
      if (this.AuthenticatorData != null)
      {
        writer.WriteAttributeString("type", this.AuthenticatorData.GetType().FullName);
      }

      //if (this.PasswordType != Authenticator.PasswordTypes.None)
      //{
      //	string data;

      //	using (MemoryStream ms = new MemoryStream())
      //	{
      //		XmlWriterSettings settings = new XmlWriterSettings();
      //		settings.Indent = true;
      //		settings.Encoding = Encoding.UTF8;
      //		using (XmlWriter encryptedwriter = XmlWriter.Create(ms, settings))
      //		{
      //			Authenticator.PasswordTypes savedpasswordType = PasswordType;
      //			PasswordType = Authenticator.PasswordTypes.None;
      //			WriteXmlString(encryptedwriter);
      //			PasswordType = savedpasswordType;
      //		}
      //		//data = Encoding.UTF8.GetString(ms.ToArray());
      //		data = Authenticator.ByteArrayToString(ms.ToArray());
      //	}

      //	string encryptedTypes;
      //	data = Authenticator.EncryptSequence(data, PasswordType, Password, out encryptedTypes);
      //	writer.WriteAttributeString("encrypted", encryptedTypes);
      //	writer.WriteString(data);
      //	writer.WriteEndElement();

      //	return;
      //}

      writer.WriteStartElement("name");
      writer.WriteValue(this.Name ?? string.Empty);
      writer.WriteEndElement();

      writer.WriteStartElement("created");
      writer.WriteValue(Convert.ToInt64((this.Created.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalMilliseconds));
      writer.WriteEndElement();

      writer.WriteStartElement("autorefresh");
      writer.WriteValue(this.AutoRefresh);
      writer.WriteEndElement();
      //
      writer.WriteStartElement("allowcopy");
      writer.WriteValue(this.AllowCopy);
      writer.WriteEndElement();
      //
      writer.WriteStartElement("copyoncode");
      writer.WriteValue(this.CopyOnCode);
      writer.WriteEndElement();
      //
      writer.WriteStartElement("hideserial");
      writer.WriteValue(this.HideSerial);
      writer.WriteEndElement();
      //
      writer.WriteStartElement("skin");
      writer.WriteValue(this.Skin ?? string.Empty);
      writer.WriteEndElement();
      //
      if (this.HotKey != null)
      {
        this.HotKey.WriteXmlString(writer);
      }

      // save the authenticator to the config file
      if (this.AuthenticatorData != null)
      {
        this.AuthenticatorData.WriteToWriter(writer);

        // save script with password and generated salt
        //if (this.AutoLogin != null)
        //{
        //	this.AutoLogin.WriteXmlString(writer, this.AuthenticatorData.PasswordType, this.AuthenticatorData.Password);
        //}
      }

      writer.WriteEndElement();
    }

    /// <summary>
    /// Create a KeyUriFormat compatible URL
    /// See https://code.google.com/p/google-authenticator/wiki/KeyUriFormat
    /// </summary>
    /// <returns>string</returns>
    public virtual string ToUrl(bool compat = false)
    {
      string type = "totp";
      string extraparams = string.Empty;

      Match match;
      string issuer = this.AuthenticatorData.Issuer;
      string label = this.Name;
      if (string.IsNullOrEmpty(issuer) == true && (match = Regex.Match(label, @"^([^\(]+)\s+\((.*?)\)(.*)")).Success == true)
      {
        issuer = match.Groups[1].Value;
        label = match.Groups[2].Value + match.Groups[3].Value;
      }
      if (string.IsNullOrEmpty(issuer) == false && (match = Regex.Match(label, @"^" + issuer + @"\s+\((.*?)\)(.*)")).Success == true)
      {
        label = match.Groups[1].Value + match.Groups[2].Value;
      }
      if (string.IsNullOrEmpty(issuer) == false)
      {
        extraparams += "&issuer=" + HttpUtility.UrlEncode(issuer);
      }

      if (this.AuthenticatorData.HMACType != Authenticator.DEFAULT_HMAC_TYPE)
      {
        extraparams += "&algorithm=" + this.AuthenticatorData.HMACType.ToString();
      }

      if (this.AuthenticatorData is BattleNetAuthenticator)
      {
        extraparams += "&serial=" + HttpUtility.UrlEncode(((BattleNetAuthenticator)this.AuthenticatorData).Serial.Replace("-", ""));
      }
      else if (this.AuthenticatorData is SteamAuthenticator)
      {
        if (compat == false)
        {
          extraparams += "&deviceid=" + HttpUtility.UrlEncode(((SteamAuthenticator)this.AuthenticatorData).DeviceId);
          extraparams += "&data=" + HttpUtility.UrlEncode(((SteamAuthenticator)this.AuthenticatorData).SteamData);
        }
      }
      else if (this.AuthenticatorData is HOTPAuthenticator)
      {
        type = "hotp";
        extraparams += "&counter=" + ((HOTPAuthenticator)this.AuthenticatorData).Counter;
      }

      string secret = HttpUtility.UrlEncode(Base32.getInstance().Encode(this.AuthenticatorData.SecretKey));

      // add the skin
      if (string.IsNullOrEmpty(this.Skin) == false && compat == false)
      {
        if (this.Skin.StartsWith("base64:") == true)
        {
          byte[] bytes = Convert.FromBase64String(this.Skin.Substring(7));
          string icon32 = Base32.getInstance().Encode(bytes);
          extraparams += "&icon=" + HttpUtility.UrlEncode("base64:" + icon32);
        }
        else
        {
          extraparams += "&icon=" + HttpUtility.UrlEncode(this.Skin.Replace("Icon.png", ""));
        }
      }

      if (this.AuthenticatorData.Period != Authenticator.DEFAULT_PERIOD)
      {
        extraparams += "&period=" + this.AuthenticatorData.Period;
      }

      var url = string.Format("otpauth://" + type + "/{0}?secret={1}&digits={2}{3}",
        (string.IsNullOrEmpty(issuer) == false ? HttpUtility.UrlPathEncode(issuer) + ":" + HttpUtility.UrlPathEncode(label) : HttpUtility.UrlPathEncode(label)),
        secret,
        this.AuthenticatorData.CodeDigits,
        extraparams);

      return url;
    }

  }

  /// <summary>
  /// Delegate for ConfigChange event
  /// </summary>
  /// <param name="source"></param>
  /// <param name="args"></param>
	public delegate void WinAuthAuthenticatorChangedHandler(WinAuthAuthenticator source, WinAuthAuthenticatorChangedEventArgs args);

  /// <summary>
  /// Change event arguments
  /// </summary>
  public class WinAuthAuthenticatorChangedEventArgs : EventArgs
  {
    public string Property { get; private set; }
    public Authenticator Authenticator { get; private set; }

    /// <summary>
    /// Default constructor
    /// </summary>
    public WinAuthAuthenticatorChangedEventArgs(string property = null, Authenticator authenticator = null)
    {
      Property = property;
      Authenticator = authenticator;
    }

  }
}
