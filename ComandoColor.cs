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
                    typeof(HostOnlyChatCommandPatch)).Patch();

                harmony.CreateClassProcessor(
                    typeof(HostOnlyProtocolPatch)).Patch();

                L.LogInfo("[COR] ComandoColor 0.4.0 carregado.");
                L.LogInfo("[COR] Host-only ativo; pedidos recebidos pelo /cmd nativo.");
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

    // Estado local do host: pedidos chegam pelo comando /cmd nativo do Among Us.
    internal static class ColorRequests
    {
        private static bool hasPending;
        private static byte pendingTargetId;
        private static byte pendingColorId;
        private static string pendingRequesterName = "";
        private static string pendingTargetName = "";

        internal static void Receive(PlayerControl requester, string args)
        {
            if (requester == null || requester.Data == null) return;

            int split = args.LastIndexOfAny(new[] { ' ', '\\t' });
            bool hasTarget = split >= 0;
            string targetText = hasTarget ? args.Substring(0, split).Trim() : "";
            string colorText = hasTarget ? args.Substring(split + 1).Trim() : args.Trim();

            bool ignored;
            int colorId = Cores.Achar(colorText, out ignored);
            if (colorId < 0)
            {
                ShowToHost("[ComandoColor] Cor não encontrada no pedido de " + requester.Data.PlayerName + ".");
                return;
            }

            bool allPlayers = hasTarget &&
                (Cores.Norm(targetText) == "all" || Cores.Norm(targetText) == "todos" ||
                 Cores.Norm(targetText) == "everyone");
            PlayerControl target = allPlayers ? null : (hasTarget ? FindPlayer(targetText) : requester);
            if (!allPlayers && (target == null || target.Data == null))
            {
                ShowToHost("[ComandoColor] Jogador não encontrado no pedido de " + requester.Data.PlayerName + ".");
                return;
            }

            pendingTargetId = allPlayers ? byte.MaxValue : target.Data.PlayerId;
            pendingColorId = (byte)colorId;
            pendingRequesterName = requester.Data.PlayerName;
            pendingTargetName = allPlayers ? "todos os jogadores" : target.Data.PlayerName;
            hasPending = true;

            ShowToHost("[ComandoColor] " + pendingRequesterName + " pediu para mudar " +
                pendingTargetName + " para " + Cores.NomeDoJogo(colorId) +
                ". Digite /accept para aceitar.");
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
            hasPending = false;
            pendingRequesterName = "";
            pendingTargetName = "";

            if (colorId >= Cores.Total())
            {
                message = "A solicitação contém uma cor inválida.";
                return false;
            }

            if (targetId == byte.MaxValue)
            {
                foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                    if (player != null && player.Data != null) player.RpcSetColor(colorId);
            }
            else
            {
                PlayerControl target = FindPlayer(targetId);
                if (target == null || target.Data == null)
                {
                    message = "O jogador da solicitação não está mais na partida.";
                    return false;
                }
                target.RpcSetColor(colorId);
            }

            message = "Solicitação de " + requester + " aceita: " + targetName +
                " agora está " + Cores.NomeDoJogo(colorId) + ".";
            return true;
        }

        private static PlayerControl FindPlayer(string identifier)
        {
            string normalized = Cores.Norm(identifier);
            foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                if (player != null && player.Data != null &&
                    Cores.Norm(player.Data.PlayerName) == normalized) return player;

            bool ignored;
            int color = Cores.Achar(identifier, out ignored);
            if (color >= 0)
                foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                    if (player != null && player.Data != null &&
                        player.Data.DefaultOutfit.ColorId == color) return player;
            return null;
        }

        private static PlayerControl FindPlayer(byte id)
        {
            foreach (PlayerControl player in PlayerControl.AllPlayerControls)
                if (player != null && player.Data != null && player.Data.PlayerId == id) return player;
            return null;
        }

        private static void ShowToHost(string message)
        {
            try
            {
                HudManager hud = HudManager.Instance;
                if (hud != null && hud.Chat != null) hud.Chat.AddChatWarning(message);
                else Plugin.L.LogWarning(message);
            }
            catch (Exception e) { Plugin.L.LogError("[COR] Erro ao mostrar pedido: " + e); }
        }
    }

    // O servidor encaminha /cmd exclusivamente ao host em salas host-only (+25).
    [HarmonyPatch(typeof(ChatController), nameof(ChatController.AddChat))]
    internal static class HostOnlyChatCommandPatch
    {
        private static bool Prefix(PlayerControl sourcePlayer, string chatText, bool censor)
        {
            try
            {
                AmongUsClient client = AmongUsClient.Instance;
                if (client == null || !client.AmHost || sourcePlayer == null ||
                    string.IsNullOrWhiteSpace(chatText)) return true;

                string text = chatText.Trim();
                if (!text.StartsWith("/cmd ", StringComparison.OrdinalIgnoreCase)) return true;

                string command = text.Substring(5).Trim();
                int split = command.IndexOfAny(new[] { ' ', '\\t' });
                string name = split < 0 ? command : command.Substring(0, split);
                string args = split < 0 ? "" : command.Substring(split + 1).Trim();

                if (name.Equals("color", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("colour", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("cor", StringComparison.OrdinalIgnoreCase))
                {
                    ColorRequests.Receive(sourcePlayer, args);
                    return false;
                }
            }
            catch (Exception e) { Plugin.L.LogError("[COR] Erro ao processar /cmd: " + e); }
            return true;
        }
    }

    // Marca o protocolo como host-only (+25), habilitando /cmd no servidor.
    [HarmonyPatch(typeof(Constants), nameof(Constants.GetBroadcastVersion))]
    internal static class HostOnlyProtocolPatch
    {
        private static void Postfix(ref int __result)
        {
            if (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost)
            {
                int revision = __result % 50;
                if (revision < 25) __result += 25;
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
            ColorRequests.AcceptLatest(out message);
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
                    ? "Uso: /cor <cor>, /cor <jogador> <cor> ou /cor all <cor>. Outros jogadores: /cmd color <cor>. Cores: "
                    : "Usage: /color <color>, /color <player> <color>, or /color all <color>. Other players: /cmd color <color>. Colors: ")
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

            if (!client.AmHost)
            {
                chat.AddChatWarning("Use /cmd color <cor> ou /cmd color <jogador> <cor> para enviar um pedido ao host.");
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

                chat.AddChatWarning("Somente o host pode aplicar cores.");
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
