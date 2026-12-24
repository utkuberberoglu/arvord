using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace ArvordAI
{
    /// <summary>
    /// The app's own words in the company's language (2026-12-06, as the server's and the pages'): the server says the language in
    /// its welcome and in its answer to the pairing (MachineWelcome / MachinePairAnswer.Language); the service keeps it in
    /// config.json and status.json, the window reads it from there. English until then, and for a language the app has no words
    /// for. One dictionary per language with the same keys; {name} places are filled from the values' properties. The logs stay
    /// English (they are read by whoever helps).
    /// </summary>
    internal static partial class Texts
    {
        public const string English = "en";

        private static readonly Dictionary<string, string> En = new()
        {
            // The window: connecting
            ["connectTitle"] = "Connect this computer to Arvord",
            ["connectIntro"] = "Paste the code from Administration → Assistant on your Arvord server. This computer will run the assistant's model; it downloads its model program (about 1.6 GB) and connects.",
            ["connect"] = "Connect",
            ["connecting"] = "Connecting…",
            ["notACode"] = "This is not a code from Administration → Assistant. Copy it again, the whole line.",
            ["codeRefused"] = "The server refused the code.",
            ["installUnfinished"] = "Installing did not finish. Open the logs in ProgramData\\ArvordAI\\logs for why.",
            ["permissionNotGivenConnect"] = "Windows asked for an administrator's permission and it was not given. Choose Connect again to allow it.",
            ["connectUnfinished"] = "Connecting did not finish: {problem}",
            // The window: how it is doing
            ["statusTitle"] = "This computer runs the Arvord assistant",
            ["theServer"] = "the server",
            ["serviceNotRunning"] = "The Arvord AI service is not running. Restart the computer, or connect it again.",
            ["programNone"] = "Model program: —",
            ["modelNone"] = "Model: —",
            ["serviceStartsItself"] = "Windows starts the service by itself; if it does not, Open logs shows why.",
            ["starting"] = "Starting… (connecting to {host})",
            ["updatesItself"] = "This window updates by itself.",
            ["belongsToNone"] = "This computer belongs to no server.",
            ["connectAgain"] = "Choose Disconnect, then connect it again with a new code from Administration → Assistant.",
            ["connectedTo"] = "Connected to {host}",
            ["cannotReach"] = "Cannot reach {host}: {problem} Trying again by itself.",
            ["connectingTo"] = "Connecting to {host}…",
            ["programRunning"] = "Model program running (Ollama {version})",
            ["gettingProgram"] = "Getting the model program: {percent}",
            ["programProblem"] = "Model program: {problem}",
            ["programStarting"] = "Starting the model program…",
            ["switchedOff"] = "Switched off in Administration → Assistant",
            ["noModel"] = "No model chosen yet: choose one in Administration → Assistant",
            ["downloading"] = "Downloading {model}: {percent}",
            ["modelReady"] = "Model ready: {model}",
            ["gettingReady"] = "Getting {model} ready…",
            ["allWell"] = "All is well. You can close this window; it keeps working in the background.",
            ["working"] = "It is working on it. This window updates by itself; closing it changes nothing.",
            ["percentOf"] = "{percent} % ({done} of {total} GB)",
            ["percentStarting"] = "starting…",
            ["openLogs"] = "Open logs",
            ["disconnect"] = "Disconnect",
            ["disconnectAsk"] = "Disconnect this computer from {server}?\n\nThe assistant stops using it, and Arvord AI is removed from it with its models.",
            ["removed"] = "Arvord AI was removed from this computer.",
            ["removeUnfinished"] = "Removing did not finish. Try again, or restart the computer and try again.",
            ["copy"] = "Copy",
            ["copyAll"] = "Copy everything shown",
            // The window: managing
            ["manage"] = "Manage",
            ["model"] = "Model",
            ["otherModel"] = "Another model from the Ollama library:",
            ["otherPlaceholder"] = "e.g. gemma3:12b",
            ["install"] = "Install",
            ["remove"] = "Remove",
            ["changeHint"] = "Changing it asks for an administrator's permission. The page in Administration → Assistant does the same.",
            ["typeModelName"] = "Type a model's name as the Ollama library gives it, like qwen3.5:9b.",
            ["assistantOn"] = "Assistant: on",
            ["assistantOff"] = "Assistant: off - it does not answer",
            ["asking"] = "Asking…",
            ["turnOff"] = "Turn off",
            ["turnOn"] = "Turn on",
            ["removeInUseAsk"] = "The assistant uses {model}. Remove it from this computer?\n\nIt does not answer until another model is installed.",
            ["inUse"] = "In use",
            ["downloadingPercent"] = "Downloading {percent}",
            ["chosenTurnOn"] = "Chosen; turn the assistant on to get it ready",
            ["gettingReadyShort"] = "Getting ready…",
            ["onComputer"] = "On this computer",
            ["needsMemory"] = "Needs more memory than this computer has",
            ["changeNotSent"] = "The change was not sent; Open logs shows why.",
            ["permissionNotGiven"] = "Windows asked for an administrator's permission and it was not given.",
            // The service's problems (the window and Administration → Assistant show them)
            ["programKeepsStopping"] = "The model program keeps stopping: {tail}",
            ["diskForModel"] = "Not enough free disk to download {model}: free some space on {drive}.",
            ["notConnected"] = "Not connected to the server: try again once it is.",
            ["modelNotReady"] = "The model is not ready.",
            ["stopped"] = "It was stopped.",
            ["notDeleted"] = "{model} was not deleted: {problem}",
            ["keyUnknown"] = "The server no longer knows this computer's key.",
            ["somethingWrong"] = "Something went wrong; see the logs.",
            ["installFailed"] = "Installing did not finish: {problem}",
            ["codeRefusedStatus"] = "The server refused the code ({status}).",
            ["cannotReachServer"] = "Could not reach {server}: {problem} Check this computer's internet connection.",
            ["diskForProgram"] = "Not enough free disk: the model program needs about {size} GB on {drive}.",
            ["archiveNoExe"] = "The model program's archive has no ollama.exe.",
            ["downloadDamaged"] = "The download of {file} was damaged (its SHA-256 did not match); it starts again.",
            ["programDidNotStart"] = "The model program did not start.",
            ["programStoppedAtStart"] = "The model program stopped as it started: {tail}",
            ["programNoAnswer"] = "The model program did not answer within a minute.",
            ["programRefused"] = "The model program refused it.",
            ["serverClosed"] = "The server closed the connection.",
            ["removedByServer"] = "This computer was removed in Administration → Assistant. Connect it again with a new code.",
            ["messageTooLong"] = "The server sent a message too long to read.",
            ["connectionFailed"] = "The connection failed.",
        };

        private static readonly Dictionary<string, string> Tr = new()
        {
            ["connectTitle"] = "Bu bilgisayarı Arvord'a bağlayın",
            ["connectIntro"] = "Arvord sunucunuzda Yönetim → Asistan'daki kodu yapıştırın. Bu bilgisayar asistanın modelini çalıştıracak; model programını (yaklaşık 1,6 GB) indirir ve bağlanır.",
            ["connect"] = "Bağlan",
            ["connecting"] = "Bağlanıyor…",
            ["notACode"] = "Bu, Yönetim → Asistan'dan alınmış bir kod değil. Satırın tamamını yeniden kopyalayın.",
            ["codeRefused"] = "Sunucu kodu kabul etmedi.",
            ["installUnfinished"] = "Kurulum tamamlanmadı. Nedenini görmek için ProgramData\\ArvordAI\\logs klasöründeki kayıtları açın.",
            ["permissionNotGivenConnect"] = "Windows yönetici izni istedi ve izin verilmedi. İzin vermek için yeniden Bağlan'ı seçin.",
            ["connectUnfinished"] = "Bağlantı tamamlanmadı: {problem}",
            ["statusTitle"] = "Bu bilgisayar Arvord asistanını çalıştırıyor",
            ["theServer"] = "sunucu",
            ["serviceNotRunning"] = "Arvord AI hizmeti çalışmıyor. Bilgisayarı yeniden başlatın ya da yeniden bağlayın.",
            ["programNone"] = "Model programı: —",
            ["modelNone"] = "Model: —",
            ["serviceStartsItself"] = "Windows hizmeti kendisi başlatır; başlatmazsa nedenini Kayıtları aç gösterir.",
            ["starting"] = "Başlıyor… ({host} adresine bağlanıyor)",
            ["updatesItself"] = "Bu pencere kendiliğinden güncellenir.",
            ["belongsToNone"] = "Bu bilgisayar hiçbir sunucuya bağlı değil.",
            ["connectAgain"] = "Bağlantıyı kes'i seçin, sonra Yönetim → Asistan'dan alacağınız yeni bir kodla yeniden bağlayın.",
            ["connectedTo"] = "{host} adresine bağlı",
            ["cannotReach"] = "{host} adresine ulaşılamıyor: {problem} Kendiliğinden yeniden deneniyor.",
            ["connectingTo"] = "{host} adresine bağlanıyor…",
            ["programRunning"] = "Model programı çalışıyor (Ollama {version})",
            ["gettingProgram"] = "Model programı alınıyor: {percent}",
            ["programProblem"] = "Model programı: {problem}",
            ["programStarting"] = "Model programı başlatılıyor…",
            ["switchedOff"] = "Yönetim → Asistan'dan kapatıldı",
            ["noModel"] = "Henüz model seçilmedi: Yönetim → Asistan'dan bir model seçin",
            ["downloading"] = "{model} indiriliyor: {percent}",
            ["modelReady"] = "Model hazır: {model}",
            ["gettingReady"] = "{model} hazırlanıyor…",
            ["allWell"] = "Her şey yolunda. Bu pencereyi kapatabilirsiniz; arka planda çalışmaya devam eder.",
            ["working"] = "Üzerinde çalışıyor. Bu pencere kendiliğinden güncellenir; kapatmak hiçbir şeyi değiştirmez.",
            ["percentOf"] = "% {percent} ({total} GB'ın {done} GB'ı)",
            ["percentStarting"] = "başlıyor…",
            ["openLogs"] = "Kayıtları aç",
            ["disconnect"] = "Bağlantıyı kes",
            ["disconnectAsk"] = "Bu bilgisayarın {server} ile bağlantısı kesilsin mi?\n\nAsistan onu kullanmayı bırakır ve Arvord AI, modelleriyle birlikte bu bilgisayardan kaldırılır.",
            ["removed"] = "Arvord AI bu bilgisayardan kaldırıldı.",
            ["removeUnfinished"] = "Kaldırma tamamlanmadı. Yeniden deneyin ya da bilgisayarı yeniden başlatıp yeniden deneyin.",
            ["copy"] = "Kopyala",
            ["copyAll"] = "Gösterilen her şeyi kopyala",
            ["manage"] = "Yönet",
            ["model"] = "Model",
            ["otherModel"] = "Ollama kitaplığından başka bir model:",
            ["otherPlaceholder"] = "ör. gemma3:12b",
            ["install"] = "Kur",
            ["remove"] = "Kaldır",
            ["changeHint"] = "Değiştirmek yönetici izni ister. Yönetim → Asistan sayfası da aynısını yapar.",
            ["typeModelName"] = "Model adını Ollama kitaplığındaki gibi yazın, örneğin qwen3.5:9b.",
            ["assistantOn"] = "Asistan: açık",
            ["assistantOff"] = "Asistan: kapalı - yanıt vermiyor",
            ["asking"] = "Soruluyor…",
            ["turnOff"] = "Kapat",
            ["turnOn"] = "Aç",
            ["removeInUseAsk"] = "Asistan {model} modelini kullanıyor. Bu bilgisayardan kaldırılsın mı?\n\nBaşka bir model kurulana kadar yanıt vermez.",
            ["inUse"] = "Kullanımda",
            ["downloadingPercent"] = "İndiriliyor {percent}",
            ["chosenTurnOn"] = "Seçildi; hazırlanması için asistanı açın",
            ["gettingReadyShort"] = "Hazırlanıyor…",
            ["onComputer"] = "Bu bilgisayarda",
            ["needsMemory"] = "Bu bilgisayarda olandan fazla bellek gerekiyor",
            ["changeNotSent"] = "Değişiklik gönderilmedi; nedenini Kayıtları aç gösterir.",
            ["permissionNotGiven"] = "Windows yönetici izni istedi ve izin verilmedi.",
            ["programKeepsStopping"] = "Model programı durup duruyor: {tail}",
            ["diskForModel"] = "{model} indirmek için yeterli boş disk yok: {drive} üzerinde yer açın.",
            ["notConnected"] = "Sunucuya bağlı değil: bağlandığında yeniden deneyin.",
            ["modelNotReady"] = "Model hazır değil.",
            ["stopped"] = "Durduruldu.",
            ["notDeleted"] = "{model} silinmedi: {problem}",
            ["keyUnknown"] = "Sunucu bu bilgisayarın anahtarını artık tanımıyor.",
            ["somethingWrong"] = "Bir sorun oluştu; kayıtlara bakın.",
            ["installFailed"] = "Kurulum tamamlanmadı: {problem}",
            ["codeRefusedStatus"] = "Sunucu kodu kabul etmedi ({status}).",
            ["cannotReachServer"] = "{server} adresine ulaşılamadı: {problem} Bu bilgisayarın internet bağlantısını denetleyin.",
            ["diskForProgram"] = "Yeterli boş disk yok: model programı {drive} üzerinde yaklaşık {size} GB istiyor.",
            ["archiveNoExe"] = "Model programının arşivinde ollama.exe yok.",
            ["downloadDamaged"] = "{file} indirmesi bozuk geldi (SHA-256 değeri tutmadı); yeniden başlıyor.",
            ["programDidNotStart"] = "Model programı başlamadı.",
            ["programStoppedAtStart"] = "Model programı başlarken durdu: {tail}",
            ["programNoAnswer"] = "Model programı bir dakika içinde yanıt vermedi.",
            ["programRefused"] = "Model programı bunu kabul etmedi.",
            ["serverClosed"] = "Sunucu bağlantıyı kapattı.",
            ["removedByServer"] = "Bu bilgisayar Yönetim → Asistan'dan kaldırıldı. Yeni bir kodla yeniden bağlayın.",
            ["messageTooLong"] = "Sunucu okunamayacak kadar uzun bir mesaj gönderdi.",
            ["connectionFailed"] = "Bağlantı kurulamadı.",
        };

        // Declared after the dictionaries it holds (static fields start in the order they are written).
        private static readonly Dictionary<string, Dictionary<string, string>> Languages = new() { [English] = En, ["tr"] = Tr };

        /// <summary>The language the app speaks now.</summary>
        public static string Language { get; private set; } = English;

        /// <summary>Speaks this language from now on (null, or one it has no words for: English); whether that changed anything.</summary>
        public static bool Use(string? language)
        {
            var next = language is not null && Languages.ContainsKey(language) ? language : English;
            if (next == Language)
                return false;
            Language = next;
            return true;
        }

        /// <summary>The words of a key in the language spoken now, its {name} places filled from the values' properties.</summary>
        public static string Of(string key, object? values = null)
        {
            var said = Languages[Language].TryGetValue(key, out var found) ? found : En.TryGetValue(key, out var english) ? english : key;
            if (values is null)
                return said;
            var given = values.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).ToDictionary(p => p.Name, p => p.GetValue(values));
            return Place().Replace(said, m => given.TryGetValue(m.Groups[1].Value, out var value)
                ? Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty
                : m.Value);
        }

        [GeneratedRegex(@"\{(\w+)\}")]
        private static partial Regex Place();
    }
}
