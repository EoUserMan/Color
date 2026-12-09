using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace ComandoColorMod
{
    [BepInPlugin(Id, "ComandoColor", "0.3.1")]
    public class Plugin : BasePlugin
    {
        public const string Id = "com.comandocolor.mod";
        internal static ManualLogSource L;

        public override void Load()
        {
            L = Log;

            try
            {
                var harmony = new Harmony(Id);

                harmony.CreateClassProcessor(
                    typeof(SendFreeChatPatch)).Patch();

                harmony.CreateClassProcessor(
                    typeof(PlayerColorRequestRpcPatch)).Patch();

                L.LogInfo("[COR] ComandoColor 0.4.0 carregado.");
                L.LogInfo("[COR] Chat normal preservado; solicitações de cor via RPC.");
            }
            catch (Exception e)
            {
                L.LogError("[COR] Erro ao instalar patches: " + e);
            }
        }
    }

    internal static class Cores
    {
        static readonly string[][] Nomes =
        {
            new[] { "red", "vermelho" },
            new[] { "blue", "azul" },
            new[] { "green", "verde", "verde-escuro", "dark green", "darkgreen" },
            new[] { "pink", "rosa" },
            new[] { "orange", "laranja" },
            new[] { "yellow", "amarelo" },
            new[] { "black", "preto" },
            new[] { "white", "branco" },
            new[] { "purple", "roxo", "lilas" },
            new[] { "brown", "marrom" },
            new[] { "cyan", "ciano" },
            new[] { "lime", "lima", "verde-claro", "light green", "verde claro", "limao" },
            new[] { "maroon", "bordo", "vinho" },
            new[] { "rose", "rosé", "rose claro", "rosa-claro", "rosa claro" },
            new[] { "banana" },
            new[] { "gray", "grey", "cinza" },
            new[] { "tan", "bege" },
            new[] { "coral" },
        };

        static readonly HashSet<string> PtSet = new HashSet<string>
        {
            "vermelho", "azul", "verde", "rosa", "laranja",
            "amarelo", "preto", "branco", "roxo", "lilas",
            "marrom", "ciano", "lima", "limao", "bordo",
            "vinho", "cinza", "bege", "verde-escuro",
            "verde-claro", "verde claro", "rosa-claro", "rosa claro"
        };

        public static string Norm(string s)
        {
            if (s == null) return "";

            s = s.Trim().ToLowerInvariant()
                .Normalize(NormalizationForm.FormD);

            var sb = new StringBuilder();

            foreach (char c in s)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) !=
                    UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }

            return sb.ToString()
                .Normalize(NormalizationForm.FormC)
                .Replace('_', ' ');
        }

        public static int Total()
        {
            try { return Palette.PlayerColors.Length; }
            catch { return Nomes.Length; }
        }

        public static string NomeDoJogo(int id)
        {
            try { return Palette.GetColorName(id); }
            catch { return id.ToString(); }
        }

        public static int Achar(string arg, out bool ptOut)
        {
            ptOut = false;
            string a = Norm(arg);

            if (a.Length == 0) return -1;

            int n;

            if (int.TryParse(a, out n))
                return n >= 0 && n < Total() ? n : -1;

            for (int i = 0; i < Total(); i++)
            {
                if (Norm(NomeDoJogo(i)) == a)
                    return i;
            }

            for (int i = 0; i < Nomes.Length && i < Total(); i++)
            {
                foreach (string nome in Nomes[i])
                {
                    if (Norm(nome) == a)
                    {
                        ptOut = PtSet.Contains(a);
                        return i;
                    }
                }
            }

            return -1;
        }

        public static string Lista()
        {
            var sb = new StringBuilder();

            for (int i = 0; i < Total(); i++)
            {
                if (i > 0) sb.Append(", ");

                sb.Append(i)
                  .Append('=')
                  .Append(NomeDoJogo(i));
            }

            return sb.ToString();
        }
    }

    // RPC próprio do ComandoColor. O host recebe o pedido e mantém
    // somente o mais recente até o comando /accept.
    [HarmonyPatch(typeof(PlayerControl), "HandleRpc")]
    internal static class PlayerColorRequestRpcPatch
    {
        internal const byte RequestRpcId = 250;

        private static bool hasPending;
        private static byte pendingRequesterId;
        private static byte pendingTargetId;
        private static byte pendingColorId;
        private static string pendingRequesterName = "";
        private static string pendingTargetName = "";

        internal static void Send(PlayerControl target, byte colorId)
        {
            if (target == null || target.Data == null)
                throw new InvalidOperationException("Jogador alvo indisponível.");
            SendRequest(target.Data.PlayerId, colorId);
        }

        internal static void SendAll(byte colorId)
        {
            SendRequest(byte.MaxValue, colorId);
        }

        private static void SendRequest(byte targetId, byte colorId)
        {
            PlayerControl local = PlayerControl.LocalPlayer;
            AmongUsClient client = AmongUsClient.Instance;

            if (local == null || client == null)
                throw new InvalidOperationException("Jogador ou conexão indisponível.");

            MethodInfo startMethod = null;
            foreach (MethodInfo method in client.GetType().GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.Name == "StartRpcImmediately" &&
                    method.GetParameters().Length == 4)
                {
                    startMethod = method;
                    break;
                }
            }

            if (startMethod == null)
                throw new MissingMethodException("StartRpcImmediately não encontrado.");

            ParameterInfo[] parameters = startMethod.GetParameters();
            object reliable = Enum.Parse(parameters[2].ParameterType, "Reliable");
            object writer = startMethod.Invoke(client, new object[]
            {
                local.NetId, RequestRpcId, reliable, -1
            });

            MethodInfo writeByte = writer.GetType().GetMethod(
                "Write", new Type[] { typeof(byte) });
            if (writeByte == null)
                throw new MissingMethodException("MessageWriter.Write(byte) não encontrado.");

            writeByte.Invoke(writer, new object[] { targetId });
            writeByte.Invoke(writer, new object[] { colorId });

            MethodInfo finishMethod = null;
            foreach (MethodInfo method in client.GetType().GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.Name == "FinishRpcImmediately" &&
                    method.GetParameters().Length == 1)
                {
                    finishMethod = method;
                    break;
                }
            }

            if (finishMethod == null)
                throw new MissingMethodException("FinishRpcImmediately não encontrado.");

            finishMethod.Invoke(client, new object[] { writer });
        }

        private static bool Prefix(
            PlayerControl __instance,
            byte __0,
            object __1)
        {
            if (__0 != RequestRpcId)
                return true;

            try
            {
                AmongUsClient client = AmongUsClient.Instance;
                if (client == null || !client.AmHost || __instance == null ||
                    __instance.Data == null)
                    return false;

                MethodInfo readByte = __1.GetType().GetMethod("ReadByte", Type.EmptyTypes);
                if (readByte == null)
                    return false;

                byte targetId = (byte)readByte.Invoke(__1, null);
                byte colorId = (byte)readByte.Invoke(__1, null);

                if (colorId >= Cores.Total())
                {
                    Plugin.L.LogWarning("[COR] Pedido recusado: ID de cor inválido.");
                    return false;
                }

                bool allPlayers = targetId == byte.MaxValue;
                PlayerControl target = allPlayers ? null : FindPlayer(targetId);
                if (!allPlayers && (target == null || target.Data == null))
                {
                    Plugin.L.LogWarning("[COR] Pedido recusado: jogador alvo não encontrado.");
                    return false;
                }

                pendingRequesterId = __instance.Data.PlayerId;
                pendingTargetId = targetId;
                pendingColorId = colorId;
                pendingRequesterName = __instance.Data.PlayerName;
                pendingTargetName = allPlayers ? "todos os jogadores" : target.Data.PlayerName;
                hasPending = true;

                string colorName = Cores.NomeDoJogo(colorId);
                ShowToHost(
                    "[ComandoColor] " + pendingRequesterName +
                    " pediu para mudar a cor de " + pendingTargetName +
                    " para " + colorName + ". Digite /accept para aceitar.");

                Plugin.L.LogInfo(
                    "[COR] Solicitação recebida de " + pendingRequesterName +
                    " para " + pendingTargetName + ": " + colorName + ".");
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] Erro ao receber solicitação de cor: " + e);
            }

            return false;
        }

        internal static bool AcceptLatest(out string message)
        {
            message = "";

            if (!hasPending)
            {
                message = "Não há solicitações de cor pendentes.";
                return false;
            }

            byte targetId = pendingTargetId;
            byte colorId = pendingColorId;
            string requester = pendingRequesterName;
            string targetName = pendingTargetName;

            // Limpa antes de aplicar para impedir uma segunda aceitação acidental.
            hasPending = false;
            pendingRequesterName = "";
            pendingTargetName = "";

            bool allPlayers = targetId == byte.MaxValue;
            PlayerControl target = allPlayers ? null : FindPlayer(targetId);
            if (!allPlayers && (target == null || target.Data == null))
            {
                message = "O jogador da solicitação não está mais na partida.";
                return false;
            }

            if (colorId >= Cores.Total())
            {
                message = "A solicitação contém uma cor inválida.";
                return false;
            }

            if (allPlayers)
            {
                foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                {
                    if (player != null && player.Data != null)
                        player.RpcSetColor(colorId);
                }
            }
            else
            {
                target.RpcSetColor(colorId);
            }

            message = "Solicitação de " + requester + " aceita: " +
                      targetName + " agora está " + Cores.NomeDoJogo(colorId) + ".";
            Plugin.L.LogInfo("[COR] Host aceitou a solicitação mais recente.");
            return true;
        }

        private static PlayerControl FindPlayer(byte playerId)
        {
            foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            {
                if (player != null && player.Data != null &&
                    player.Data.PlayerId == playerId)
                    return player;
            }

            return null;
        }

        private static void ShowToHost(string message)
        {
            try
            {
                HudManager hud = HudManager.Instance;
                if (hud != null && hud.Chat != null)
                    hud.Chat.AddChatWarning(message);
                else
                    Plugin.L.LogWarning(message);
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] Não foi possível mostrar mensagem ao host: " + e);
            }
        }
    }

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.SendFreeChat))]
    internal static class SendFreeChatPatch
    {
        static bool Prefix(ChatController __instance)
        {
            try
            {
                var campo = __instance.freeChatField;
                if (campo == null)
                    return true;

                // O chat vanilla continua cuidando de qualquer mensagem normal.
                string bruto = campo.Text;
                if (string.IsNullOrWhiteSpace(bruto))
                    return true;

                string t = bruto.Trim();
                int esp = t.IndexOfAny(new[] { ' ', '\t' });
                string cmd = (esp < 0 ? t : t.Substring(0, esp)).ToLowerInvariant();
                string arg = esp < 0 ? "" : t.Substring(esp + 1).Trim();

                if (cmd == "/accept")
                {
                    campo.Clear();
                    Aceitar(__instance);
                    return false;
                }

                if (cmd != "/color" && cmd != "/colour" && cmd != "/cor")
                    return true;

                // Comandos do mod não são enviados como mensagens públicas.
                campo.Clear();
                Executar(__instance, arg, cmd == "/cor");
                return false;
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] Erro ao processar chat: " + e);
                return true;
            }
        }

        private static void Aceitar(ChatController chat)
        {
            AmongUsClient client = AmongUsClient.Instance;
            if (client == null || !client.AmHost)
            {
                chat.AddChatWarning("Somente o host pode usar /accept.");
                return;
            }

            string message;
            PlayerColorRequestRpcPatch.AcceptLatest(out message);
            chat.AddChatWarning(message);
        }

        static void Executar(ChatController chat, string arg, bool pt)
        {
            string a = Cores.Norm(arg);

            if (a == "" || a == "list" || a == "lista" ||
                a == "cores" || a == "colors" || a == "help" || a == "ajuda")
            {
                chat.AddChatWarning(
                    (pt
                    ? "Uso: /cor <cor>, /cor <jogador> <cor> ou /cor all <cor>. Cores: "
                    : "Usage: /color <color>, /color <player> <color>, or /color all <color>. Colors: ")
                    + Cores.Lista());
                return;
            }

            PlayerControl local = PlayerControl.LocalPlayer;
            AmongUsClient client = AmongUsClient.Instance;

            if (local == null || client == null)
            {
                chat.AddChatWarning("Jogador ou conexão não encontrada.");
                return;
            }

            int split = arg.LastIndexOfAny(new[] { ' ', '\t' });
            bool hasTarget = split >= 0;
            string targetText = hasTarget ? arg.Substring(0, split).Trim() : "";
            string colorText = hasTarget ? arg.Substring(split + 1).Trim() : arg.Trim();

            bool ptColor;
            int colorId = Cores.Achar(colorText, out ptColor);
            if (colorId < 0)
            {
                chat.AddChatWarning(
                    (pt ? "Cor não encontrada: " : "Color not found: ") + colorText);
                return;
            }
            if (ptColor) pt = true;

            bool allPlayers = hasTarget &&
                (Cores.Norm(targetText) == "all" ||
                 Cores.Norm(targetText) == "todos" ||
                 Cores.Norm(targetText) == "everyone");

            PlayerControl target = local;
            if (hasTarget && !allPlayers)
            {
                target = FindTarget(targetText, out int matches);
                if (matches == 0 || target == null)
                {
                    chat.AddChatWarning("Nenhum jogador encontrado: " + targetText);
                    return;
                }
                if (matches > 1)
                {
                    chat.AddChatWarning(
                        "Mais de um jogador corresponde a essa cor. Use o nome do jogador.");
                    return;
                }
            }

            string targetName = target.Data.PlayerName;
            string colorName = Cores.NomeDoJogo(colorId);

            try
            {
                if (client.AmHost)
                {
                    if (allPlayers)
                    {
                        foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                        {
                            if (player != null && player.Data != null)
                                player.RpcSetColor((byte)colorId);
                        }
                        chat.AddChatWarning(
                            (pt ? "A cor de todos os jogadores foi alterada para " :
                                  "Everyone's color was changed to ") + colorName + ".");
                    }
                    else
                    {
                        target.RpcSetColor((byte)colorId);
                        chat.AddChatWarning(
                            target == local
                            ? (pt ? "Sua cor foi alterada para " : "Your color was changed to ") + colorName + "."
                            : (pt ? "Cor de " : "Changed ") + targetName +
                              (pt ? " alterada para " : "'s color to ") + colorName + ".");
                    }
                    return;
                }

                // Jogadores que não são host enviam um pedido ao host.
                if (allPlayers)
                    PlayerColorRequestRpcPatch.SendAll((byte)colorId);
                else
                    PlayerColorRequestRpcPatch.Send(target, (byte)colorId);

                chat.AddChatWarning(
                    "Solicitação enviada ao host: " +
                    (allPlayers ? "todos os jogadores" : targetName) +
                    " para " + colorName + ". Aguarde /accept.");
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] Erro ao solicitar/aplicar cor: " + e);
                chat.AddChatWarning("Não foi possível enviar ou aplicar a mudança de cor.");
            }
        }

        private static PlayerControl FindTarget(string identifier, out int matches)
        {
            PlayerControl found = null;
            matches = 0;
            string normalized = Cores.Norm(identifier);

            foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            {
                if (player == null || player.Data == null)
                    continue;

                if (Cores.Norm(player.Data.PlayerName) == normalized)
                {
                    found = player;
                    matches++;
                }
            }

            if (matches > 0)
                return found;

            bool ignored;
            int currentColor = Cores.Achar(identifier, out ignored);
            if (currentColor < 0)
                return null;

            foreach (PlayerControl player in PlayerControl.AllPlayerControls)
            {
                if (player == null || player.Data == null)
                    continue;

                if (player.Data.DefaultOutfit.ColorId == currentColor)
                {
                    found = player;
                    matches++;
                }
            }

            return found;
        }
    }
}
