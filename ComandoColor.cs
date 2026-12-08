using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace ComandoColorMod
{
    [BepInPlugin(Id, "ComandoColor", "0.1.1")]
    public class Plugin : BasePlugin
    {
        public const string Id = "com.comandocolor.mod";
        internal static ManualLogSource L;

        public override void Load()
        {
            L = Log;
            try
            {
                new Harmony(Id).CreateClassProcessor(typeof(SendFreeChatPatch)).Patch();
                L.LogInfo("[COR] patch ok: ChatController.SendFreeChat");
            }
            catch (Exception e)
            {
                L.LogError("[COR] patch FALHOU: " + e);
            }

            L.LogInfo("[COR] ComandoColor 0.1.1 carregado.");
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
                return (n >= 0 && n < Total()) ? n : -1;

            for (int i = 0; i < Total(); i++)
            {
                if (Norm(NomeDoJogo(i)) == a)
                    return i;
            }

            for (int i = 0; i < Nomes.Length && i < Total(); i++)
            {
                for (int j = 0; j < Nomes[i].Length; j++)
                {
                    if (Norm(Nomes[i][j]) == a)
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

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.SendFreeChat))]
    internal static class SendFreeChatPatch
    {
        static bool Prefix(ChatController __instance)
        {
            try
            {
                var campo = __instance.freeChatField;

                if (campo == null) return true;

                string bruto = campo.Text;

                if (string.IsNullOrWhiteSpace(bruto))
                    return true;

                string t = bruto.Trim();

                int esp = t.IndexOfAny(new[] { ' ', '\t' });

                string cmd = (esp < 0 ? t : t.Substring(0, esp))
                    .ToLowerInvariant();

                string arg = esp < 0 ? "" :
                    t.Substring(esp + 1).Trim();

                if (cmd != "/color" &&
                    cmd != "/colour" &&
                    cmd != "/cor")
                    return true;

                bool pt = cmd == "/cor";

                Plugin.L.LogInfo("[COR] comando: " + t);

                campo.Clear();

                Executar(__instance, arg, pt);

                return false;
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] SendFreeChatPatch: " + e);
                return true;
            }
        }

        static void Executar(ChatController chat, string arg, bool pt)
        {
            string a = Cores.Norm(arg);

            if (a == "" || a == "list" || a == "lista" ||
                a == "cores" || a == "colors" ||
                a == "help" || a == "ajuda")
            {
                chat.AddChatWarning(
                    (pt
                    ? "Uso: /cor <nome ou número>. Cores: "
                    : "Usage: /color <name or number>. Colors: ")
                    + Cores.Lista());

                return;
            }

            // Não exige mais LobbyBehaviour.Instance.
            // Assim, o comando também pode ser executado durante a partida.

            var lp = PlayerControl.LocalPlayer;
            var cli = AmongUsClient.Instance;

            if (lp == null || cli == null)
            {
                chat.AddChatWarning(
                    pt
                    ? "Jogador ou conexão não encontrado."
                    : "Player or connection not found.");

                return;
            }

            bool ptNome;
            int id = Cores.Achar(arg, out ptNome);

            if (ptNome) pt = true;

            if (id < 0)
            {
                chat.AddChatWarning(
                    (pt ? "Cor não encontrada: " : "Color not found: ")
                    + arg
                    + (pt
                    ? ". Use /cor lista."
                    : ". Use /color list."));

                return;
            }

            string nome = Cores.NomeDoJogo(id);

            try
            {
                if (cli.AmHost)
                {
                    lp.RpcSetColor((byte)id);

                    chat.AddChatWarning(
                        (pt ? "Cor alterada para " : "Color changed to ")
                        + nome + ".");
                }
                else
                {
                    lp.CmdCheckColor((byte)id);

                    chat.AddChatWarning(
                        (pt
                        ? "Pedido de alteração enviado ao host: "
                        : "Color change request sent to host: ")
                        + nome
                        + (pt
                        ? " (o host pode recusar se estiver em uso)."
                        : " (the host may refuse if taken)."));
                }

                Plugin.L.LogInfo(
                    "[COR] cor id=" + id +
                    " (" + nome + ") host=" + cli.AmHost);
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] Erro ao trocar cor: " + e);

                chat.AddChatWarning(
                    pt
                    ? "Não foi possível trocar a cor."
                    : "Could not change color.");
            }
        }
    }
}
