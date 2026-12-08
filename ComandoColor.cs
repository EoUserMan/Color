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
    [BepInPlugin(Id, "ComandoColor", "0.2.0")]
    public class Plugin : BasePlugin
    {
        public const string Id = "com.comandocolor.mod";
        internal static ManualLogSource L;

        public override void Load()
        {
            L = Log;

            try
            {
                new Harmony(Id)
                    .CreateClassProcessor(typeof(SendFreeChatPatch))
                    .Patch();

                L.LogInfo("[COR] Chat patch instalado.");
            }
            catch (Exception e)
            {
                L.LogError("[COR] Erro ao instalar patch: " + e);
            }

            L.LogInfo("[COR] ComandoColor 0.2.0 carregado.");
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

                string cmd = (esp < 0
                    ? t
                    : t.Substring(0, esp)).ToLowerInvariant();

                string arg = esp < 0
                    ? ""
                    : t.Substring(esp + 1).Trim();

                if (cmd != "/color" &&
                    cmd != "/colour" &&
                    cmd != "/cor")
                    return true;

                bool pt = cmd == "/cor";

                campo.Clear();

                Executar(__instance, arg, pt);

                return false;
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] Erro no chat: " + e);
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
                    ? "Uso: /cor <cor> ou /cor <jogador> <nova cor>. Cores: "
                    : "Usage: /color <color> or /color <player> <new color>. Colors: ")
                    + Cores.Lista());

                return;
            }

            var local = PlayerControl.LocalPlayer;
            var cli = AmongUsClient.Instance;

            if (local == null || cli == null)
            {
                chat.AddChatWarning("Jogador ou conexão não encontrada.");
                return;
            }

            // Um único argumento: altera a própria cor.
            if (arg.IndexOfAny(new[] { ' ', '\t' }) < 0)
            {
                bool ptNome;
                int id = Cores.Achar(arg, out ptNome);

                if (id < 0)
                {
                    chat.AddChatWarning(
                        (pt ? "Cor não encontrada: " : "Color not found: ")
                        + arg);
                    return;
                }

                if (ptNome) pt = true;

                string nome = Cores.NomeDoJogo(id);

                try
                {
                    if (cli.AmHost)
                    {
                        local.RpcSetColor((byte)id);
                    }
                    else
                    {
                        local.CmdCheckColor((byte)id);
                    }

                    chat.AddChatWarning(
                        (pt ? "Sua cor foi alterada para " :
                              "Your color was changed to ") + nome + ".");
                }
                catch (Exception e)
                {
                    Plugin.L.LogError("[COR] Erro na própria cor: " + e);
                    chat.AddChatWarning("Não foi possível trocar sua cor.");
                }

                return;
            }

            // Dois ou mais argumentos:
            // /color cyan blue
            // /color EoUser blue
            // O último argumento é a nova cor.
            int ultimoEspaco = arg.LastIndexOfAny(new[] { ' ', '\t' });

            string identificador = arg.Substring(0, ultimoEspaco).Trim();
            string novaCorTexto = arg.Substring(ultimoEspaco + 1).Trim();

            if (identificador.Length == 0 || novaCorTexto.Length == 0)
            {
                chat.AddChatWarning("Uso: /color <jogador ou cor atual> <nova cor>");
                return;
            }

            bool ptNova;
            int novaCor = Cores.Achar(novaCorTexto, out ptNova);

            if (novaCor < 0)
            {
                chat.AddChatWarning("Nova cor não encontrada: " + novaCorTexto);
                return;
            }

            if (ptNova) pt = true;

            // Procura primeiro pelo nome exato do jogador.
            PlayerControl encontrado = null;
            int quantidade = 0;

            foreach (PlayerControl jogador in PlayerControl.AllPlayerControls)
            {
                if (jogador == null || jogador.Data == null)
                    continue;

                if (Cores.Norm(jogador.Data.PlayerName) ==
                    Cores.Norm(identificador))
                {
                    encontrado = jogador;
                    quantidade++;
                }
            }

            // Se não encontrou pelo nome, procura pela cor atual.
            if (quantidade == 0)
            {
                bool ptIdentificador;
                int corAtual = Cores.Achar(identificador, out ptIdentificador);

                if (corAtual >= 0)
                {
                    foreach (PlayerControl jogador in PlayerControl.AllPlayerControls)
                    {
                        if (jogador == null || jogador.Data == null)
                            continue;

                        if (jogador.Data.DefaultOutfit.ColorId == corAtual)
                        {
                            encontrado = jogador;
                            quantidade++;
                        }
                    }
                }
            }

            if (quantidade == 0 || encontrado == null)
            {
                chat.AddChatWarning(
                    (pt ? "Nenhum jogador encontrado: " :
                          "No player found: ") + identificador);
                return;
            }

            if (quantidade > 1)
            {
                chat.AddChatWarning(
                    (pt
                    ? "Mais de um jogador corresponde a essa cor. Use o nome."
                    : "More than one player has that color. Use their name."));
                return;
            }

            string nomeJogador = encontrado.Data.PlayerName;
            string nomeNovaCor = Cores.NomeDoJogo(novaCor);

            try
            {
                // O jogador pode alterar a própria cor sem ser host.
                if (encontrado == local)
                {
                    if (cli.AmHost)
                        encontrado.RpcSetColor((byte)novaCor);
                    else
                        encontrado.CmdCheckColor((byte)novaCor);

                    chat.AddChatWarning(
                        (pt ? "Sua cor foi alterada para " :
                              "Your color was changed to ")
                        + nomeNovaCor + ".");

                    return;
                }

                // Alterar outro jogador exige autoridade do host.
                if (!cli.AmHost)
                {
                    chat.AddChatWarning(
                        pt
                        ? "Você precisa ser o host para mudar a cor de outro jogador."
                        : "You must be the host to change another player's color.");

                    return;
                }

                encontrado.RpcSetColor((byte)novaCor);

                chat.AddChatWarning(
                    (pt ? "Cor de " : "Changed ")
                    + nomeJogador
                    + (pt ? " alterada para " : "'s color to ")
                    + nomeNovaCor + ".");

                Plugin.L.LogInfo(
                    "[COR] Jogador " + nomeJogador +
                    " recebeu a cor " + novaCor +
                    " (" + nomeNovaCor + ").");
            }
            catch (Exception e)
            {
                Plugin.L.LogError("[COR] Erro ao mudar cor de outro jogador: " + e);

                chat.AddChatWarning(
                    pt
                    ? "Não foi possível mudar a cor desse jogador."
                    : "Could not change that player's color.");
            }
        }
    }
}
