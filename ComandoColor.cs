// ComandoColor — comando /color (e /cor) no chat do lobby do Among Us.
// NÃO COMPILADO E NÃO TESTADO: escrito a partir das assinaturas da interop/Assembly-CSharp.dll 2026.12.1.
//
// Uso (no chat livre, dentro do lobby):
//   /color red        /cor vermelho       /color 5       /color list      /cor lista
// - Host:     troca a sua cor direto (RpcSetColor), mesmo se outro jogador já usa essa cor.
// - Não host: pede ao host (CmdCheckColor); o host pode recusar se a cor estiver ocupada.
// - A mensagem do comando NÃO é enviada ao chat; o resultado aparece só para você.
// Reconhece nomes em português e inglês, e também os nomes do idioma atual do jogo.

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
    [BepInPlugin(Id, "ComandoColor", "0.1.0")]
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
            catch (Exception e) { L.LogError("[COR] patch FALHOU: " + e); }
            L.LogInfo("[COR] ComandoColor 0.1.0 carregado.");
        }
    }

    internal static class Cores
    {
        // Ordem clássica das cores do Among Us (id -> nomes). Serve para o idioma que NÃO é o do jogo;
        // o idioma do jogo é lido direto de Palette.GetColorName e tem prioridade.
        static readonly string[][] Nomes =
        {
            /* 0*/ new[] { "red", "vermelho" },
            /* 1*/ new[] { "blue", "azul" },
            /* 2*/ new[] { "green", "verde", "verde-escuro", "dark green", "darkgreen" },
            /* 3*/ new[] { "pink", "rosa" },
            /* 4*/ new[] { "orange", "laranja" },
            /* 5*/ new[] { "yellow", "amarelo" },
            /* 6*/ new[] { "black", "preto" },
            /* 7*/ new[] { "white", "branco" },
            /* 8*/ new[] { "purple", "roxo", "lilas" },
            /* 9*/ new[] { "brown", "marrom" },
            /*10*/ new[] { "cyan", "ciano" },
            /*11*/ new[] { "lime", "lima", "verde-claro", "light green", "verde claro", "limao" },
            /*12*/ new[] { "maroon", "bordo", "vinho" },
            /*13*/ new[] { "rose", "rosé", "rose claro", "rosa-claro", "rosa claro" },
            /*14*/ new[] { "banana" },
            /*15*/ new[] { "gray", "grey", "cinza" },
            /*16*/ new[] { "tan", "bege" },
            /*17*/ new[] { "coral" },
        };

        static readonly HashSet<string> PtSet = new HashSet<string>
        {
            "vermelho", "azul", "verde", "rosa", "laranja", "amarelo", "preto", "branco", "roxo", "lilas",
            "marrom", "ciano", "lima", "limao", "bordo", "vinho", "cinza", "bege",
            "verde-escuro", "verde-claro", "verde claro", "rosa-claro", "rosa claro",
        };

        public static string Norm(string s)
        {
            if (s == null) return "";
            s = s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in s)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString().Normalize(NormalizationForm.FormC).Replace('_', ' ');
        }

        public static int Total()
        {
            try { return Palette.PlayerColors.Length; } catch { return Nomes.Length; }
        }

        public static string NomeDoJogo(int id)
        {
            try { return Palette.GetColorName(id); } catch { return id.ToString(); }
        }

        // devolve -1 se não achar; ptOut indica se o nome veio da tabela em português
        public static int Achar(string arg, out bool ptOut)
        {
            ptOut = false;
            string a = Norm(arg);
            if (a.Length == 0) return -1;

            int n;
            if (int.TryParse(a, out n)) return (n >= 0 && n < Total()) ? n : -1;

            // 1) nomes do idioma atual do jogo
            for (int i = 0; i < Total(); i++)
                if (Norm(NomeDoJogo(i)) == a) return i;

            // 2) tabela em português e inglês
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
                sb.Append(i).Append('=').Append(NomeDoJogo(i));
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
                if (string.IsNullOrWhiteSpace(bruto)) return true;

                string t = bruto.Trim();
                int esp = t.IndexOfAny(new[] { ' ', '\t' });
                string cmd = (esp < 0 ? t : t.Substring(0, esp)).ToLowerInvariant();
                string arg = esp < 0 ? "" : t.Substring(esp + 1).Trim();

                if (cmd != "/color" && cmd != "/colour" && cmd != "/cor") return true; // chat normal

                bool pt = cmd == "/cor";
                Plugin.L.LogInfo("[COR] comando: " + t);
                campo.Clear();              // não envia ao chat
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
            if (a == "" || a == "list" || a == "lista" || a == "cores" || a == "colors" || a == "help" || a == "ajuda")
            {
                chat.AddChatWarning((pt ? "Uso: /cor <nome ou número>. Cores: " : "Usage: /color <name or number>. Colors: ") + Cores.Lista());
                return;
            }

            if (LobbyBehaviour.Instance == null)
            {
                chat.AddChatWarning(pt ? "O /cor só funciona dentro do lobby." : "/color only works inside the lobby.");
                return;
            }

            bool ptNome;
            int id = Cores.Achar(arg, out ptNome);
            if (ptNome) pt = true;
            if (id < 0)
            {
                chat.AddChatWarning((pt ? "Cor não encontrada: " : "Color not found: ") + arg + (pt ? ". Use /cor lista." : ". Use /color list."));
                return;
            }

            var lp = PlayerControl.LocalPlayer;
            var cli = AmongUsClient.Instance;
            if (lp == null || cli == null) return;

            string nome = Cores.NomeDoJogo(id);
            if (cli.AmHost)
            {
                lp.RpcSetColor((byte)id);
                chat.AddChatWarning((pt ? "Cor alterada para " : "Color changed to ") + nome + ".");
            }
            else
            {
                lp.CmdCheckColor((byte)id);
                chat.AddChatWarning((pt ? "Pedi ao host a cor " : "Asked the host for color ") + nome
                    + (pt ? " (ele pode recusar se estiver em uso)." : " (it may be refused if taken)."));
            }
            Plugin.L.LogInfo("[COR] cor id=" + id + " (" + nome + ") host=" + cli.AmHost);
        }
    }
}
