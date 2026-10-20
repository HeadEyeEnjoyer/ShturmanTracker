namespace TarkovLiveMap.Services;

static class ServerText
{
    static readonly string[] Languages = ["de", "en", "ru", "fr", "es", "it", "pl", "cs", "tr", "ja", "ko", "zh"];

    static readonly Dictionary<string, Dictionary<string, (string Title, string Text)>> Deny = new()
    {
        ["de"] = new()
        {
            ["off"] = ("Handy-Zugriff ist aus", "Schalte ihn am PC im Tool unter „Handy verbinden“ ein und scanne den QR-Code."),
            ["stale"] = ("QR-Code veraltet", "Der Code wurde am PC erneuert. Scanne den aktuellen QR-Code im Tool unter „Handy verbinden“."),
            ["unpaired"] = ("Nicht verbunden", "Scanne am PC im Tool unter „Handy verbinden“ den QR-Code."),
        },
        ["en"] = new()
        {
            ["off"] = ("Phone access is off", "Turn it on in the tool on your PC under “Connect phone” and scan the QR code."),
            ["stale"] = ("QR code expired", "The code was renewed on the PC. Scan the current QR code in the tool under “Connect phone”."),
            ["unpaired"] = ("Not connected", "On your PC, open “Connect phone” in the tool and scan the QR code."),
        },
        ["ru"] = new()
        {
            ["off"] = ("Доступ с телефона выключен", "Включите его на ПК в разделе «Подключить телефон» и отсканируйте QR-код."),
            ["stale"] = ("QR-код устарел", "Код был обновлён на ПК. Отсканируйте актуальный QR-код в разделе «Подключить телефон»."),
            ["unpaired"] = ("Не подключено", "Откройте на ПК раздел «Подключить телефон» и отсканируйте QR-код."),
        },
        ["fr"] = new()
        {
            ["off"] = ("Accès mobile désactivé", "Activez-le sur le PC dans « Connecter le téléphone » et scannez le QR code."),
            ["stale"] = ("QR code expiré", "Le code a été renouvelé sur le PC. Scannez le QR code actuel dans « Connecter le téléphone »."),
            ["unpaired"] = ("Non connecté", "Sur le PC, ouvrez « Connecter le téléphone » et scannez le QR code."),
        },
        ["es"] = new()
        {
            ["off"] = ("Acceso desde el móvil desactivado", "Actívalo en el PC, en «Conectar móvil», y escanea el código QR."),
            ["stale"] = ("Código QR caducado", "El código se ha renovado en el PC. Escanea el código QR actual en «Conectar móvil»."),
            ["unpaired"] = ("No conectado", "En el PC, abre «Conectar móvil» y escanea el código QR."),
        },
        ["it"] = new()
        {
            ["off"] = ("Accesso da telefono disattivato", "Attivalo sul PC in «Collega telefono» e scansiona il codice QR."),
            ["stale"] = ("Codice QR scaduto", "Il codice è stato rinnovato sul PC. Scansiona il codice QR attuale in «Collega telefono»."),
            ["unpaired"] = ("Non collegato", "Sul PC apri «Collega telefono» e scansiona il codice QR."),
        },
        ["pl"] = new()
        {
            ["off"] = ("Dostęp z telefonu jest wyłączony", "Włącz go na PC w sekcji „Połącz telefon” i zeskanuj kod QR."),
            ["stale"] = ("Kod QR wygasł", "Kod został odnowiony na PC. Zeskanuj aktualny kod QR w sekcji „Połącz telefon”."),
            ["unpaired"] = ("Brak połączenia", "Na PC otwórz „Połącz telefon” i zeskanuj kod QR."),
        },
        ["cs"] = new()
        {
            ["off"] = ("Přístup z telefonu je vypnutý", "Zapněte ho na PC v části „Připojit telefon“ a naskenujte QR kód."),
            ["stale"] = ("QR kód vypršel", "Kód byl na PC obnoven. Naskenujte aktuální QR kód v části „Připojit telefon“."),
            ["unpaired"] = ("Nepřipojeno", "Na PC otevřete „Připojit telefon“ a naskenujte QR kód."),
        },
        ["tr"] = new()
        {
            ["off"] = ("Telefon erişimi kapalı", "Bilgisayardaki araçta \"Telefonu bağla\" bölümünden açın ve QR kodunu tarayın."),
            ["stale"] = ("QR kodunun süresi doldu", "Kod bilgisayarda yenilendi. \"Telefonu bağla\" bölümündeki güncel QR kodunu tarayın."),
            ["unpaired"] = ("Bağlı değil", "Bilgisayarda \"Telefonu bağla\" bölümünü açın ve QR kodunu tarayın."),
        },
        ["ja"] = new()
        {
            ["off"] = ("スマホからのアクセスはオフです", "PCのツールで「スマホ接続」からオンにして、QRコードを読み取ってください。"),
            ["stale"] = ("QRコードの有効期限切れ", "PCでコードが更新されました。「スマホ接続」に表示されている最新のQRコードを読み取ってください。"),
            ["unpaired"] = ("未接続", "PCのツールで「スマホ接続」を開き、QRコードを読み取ってください。"),
        },
        ["ko"] = new()
        {
            ["off"] = ("휴대폰 접속이 꺼져 있습니다", "PC의 도구에서 '휴대폰 연결'을 켜고 QR 코드를 스캔하세요."),
            ["stale"] = ("QR 코드가 만료되었습니다", "PC에서 코드가 갱신되었습니다. '휴대폰 연결'의 최신 QR 코드를 스캔하세요."),
            ["unpaired"] = ("연결되지 않음", "PC의 도구에서 '휴대폰 연결'을 열고 QR 코드를 스캔하세요."),
        },
        ["zh"] = new()
        {
            ["off"] = ("手机访问已关闭", "请在电脑上的工具中打开“连接手机”，然后扫描二维码。"),
            ["stale"] = ("二维码已过期", "电脑上的代码已更新。请扫描“连接手机”中的最新二维码。"),
            ["unpaired"] = ("未连接", "请在电脑上的工具中打开“连接手机”并扫描二维码。"),
        },
    };

    public static string PickLanguage(string? acceptLanguage)
    {
        foreach (var part in (acceptLanguage ?? "").Split(','))
        {
            var tag = part.Split(';')[0].Trim();
            if (tag.Length < 2) continue;
            var code = tag[..2].ToLowerInvariant();
            if (Deny.ContainsKey(code)) return code;
        }
        return "en";
    }

    public static (string Title, string Text) DenyText(string reason, string lang) =>
        (Deny.TryGetValue(lang, out var texts) ? texts : Deny["en"])[reason];

    static readonly Dictionary<string, string> Presence = new()
    {
        ["menu"] = "In menu",
        ["search"] = "Searching for raid",
        ["searchMap"] = "Searching: {map}",
        ["load"] = "Raid loading",
        ["loadMap"] = "Loading {map}",
        ["raid"] = "In raid",
        ["raidMap"] = "In raid: {map}",
        ["solo"] = "Solo",
        ["group"] = "Group ({n})",
    };

    public static string PresenceText(string key, string? map = null, int n = 0) =>
        Presence[key].Replace("{map}", map).Replace("{n}", n.ToString());

    public static string UiLanguage(string? chosen, string? gameLanguage)
    {
        if (chosen != null && Languages.Contains(chosen)) return chosen;
        var game = gameLanguage != null ? TarkovData.NormalizeLanguage(gameLanguage) : "en";
        return Languages.Contains(game) ? game : "en";
    }
}
