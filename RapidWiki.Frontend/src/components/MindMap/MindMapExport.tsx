import { Select } from "@/design-system/Selectors";
import * as Popover from "@radix-ui/react-popover";
import { Download, FileImage, FileText } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { isAxiosError } from "axios";
import { getOperationError } from "@/api/operationError";
import { Button } from "@/design-system/Controls";
import { useTheme } from "@/contexts/ThemeContext";
import { useToast } from "@/contexts/ToastContext";
import { downloadBlob, getDownloadFileName } from "@/lib/download";
import type { PngScale } from "@/lib/mind-map-png";
import { getMindMapExport } from "@/services/mindMapService";
import styles from "./MindMapExport.module.css";

type Source = { versao: number } | { revisaoId: string; confirm: () => Promise<number | null> };
type Format = "png" | "pdf";

export function MindMapExport({ id, source, disabled }: {
    id: string; source: Source; disabled?: boolean;
}) {
    const { theme } = useTheme();
    const notify = useToast();
    const [open, setOpen] = useState(false);
    const [format, setFormat] = useState<Format>("png");
    const [scale, setScale] = useState<PngScale>("2");
    const [background, setBackground] = useState("branco");
    const [paper, setPaper] = useState("a4");
    const [orientation, setOrientation] = useState("auto");
    const [issue, setIssue] = useState("");
    const [fitAvailable, setFitAvailable] = useState(false);
    const [working, setWorking] = useState(false);
    const current = useRef<AbortController | null>(null);

    useEffect(() => () => current.current?.abort(), []);

    async function run() {
        if (current.current || disabled) return;
        const controller = new AbortController();
        const signal = controller.signal;
        current.current = controller;
        setWorking(true);
        setIssue("");
        try {
            const version = "confirm" in source ? await source.confirm() : source.versao;
            signal.throwIfAborted();
            if (version === null) {
                const message = "Não foi possível confirmar as alterações do rascunho. Aguarde a sincronização e tente novamente.";
                setIssue(message);
                notify({ type: "warning", message });
                return;
            }
            const response = await getMindMapExport(id, format === "png" ? "svg" : "pdf", {
                versao: version,
                ...("revisaoId" in source && { revisaoId: source.revisaoId }),
                ...(format === "png" ? { fundo: background === "tema" ? (theme === "dark" ? "escuro" : "claro") : background }
                    : { papel: paper, orientacao: orientation }),
            }, signal);
            const type = format === "png" ? "image/svg+xml" : "application/pdf";
            if (response.data.type !== type || !response.data.size) throw new Error("Arquivo inválido.");
            const name = getDownloadFileName(response.headers["content-disposition"], `mapa-mental.${format}`);
            if (format === "png") {
                const { renderMindMapPng, PngSizeError } = await import("@/lib/mind-map-png");
                try {
                    const image = await renderMindMapPng(response.data, scale, signal);
                    downloadBlob(image, name.replace(/\.svg$/i, ".png"));
                } catch (error) {
                    if (!(error instanceof PngSizeError)) throw error;
                    setFitAvailable(true);
                    setIssue(error.message);
                    notify({ type: "warning", message: error.message });
                    return;
                }
            } else {
                signal.throwIfAborted();
                downloadBlob(response.data, name);
            }
            notify({ type: "success", message: `Mapa exportado como ${format.toUpperCase()}.` });
            setOpen(false);
        } catch (error) {
            if (signal.aborted) return;
            let detail: string | undefined;
            if (isAxiosError(error) && error.response?.status === 409) {
                detail = "A versão do mapa mudou durante a exportação. Atualize a visualização ou tente novamente no editor.";
            } else if (isAxiosError(error) && error.response?.status === 400 && error.response.data instanceof Blob) {
                const problem = await error.response.data.text().then(value => JSON.parse(value) as { title?: string }).catch(() => null);
                if (problem?.title?.startsWith("O mapa ficaria ilegível") || problem?.title?.startsWith("O mapa excede o limite"))
                    detail = problem.title;
            }
            if (signal.aborted) return;
            const message = getOperationError(error, "Não foi possível exportar o mapa.", detail);
            if (message) {
                setIssue(message);
                notify({ type: "error", message });
            }
        } finally {
            current.current = null;
            if (!signal.aborted) setWorking(false);
        }
    }

    return <Popover.Root open={open} onOpenChange={value => { if (!working) setOpen(value); }}>
        <Popover.Trigger asChild>
            <Button disabled={disabled} loading={working}>
                {!working && <Download size={16} aria-hidden="true" />} {working ? "Exportando…" : "Exportar"}
            </Button>
        </Popover.Trigger>
        <Popover.Portal>
            <Popover.Content data-rw-theme={theme} className={styles.content} align="end" sideOffset={6} aria-label="Opções de exportação">
                <form onSubmit={event => { event.preventDefault(); void run(); }}>
                    <fieldset disabled={working || disabled} className={styles.options}>
                        <div className={styles.formats} role="group" aria-label="Formato">
                            {([["png", FileImage], ["pdf", FileText]] as const).map(([item, Icon]) =>
                                <button key={item} type="button" aria-pressed={format === item}
                                    onClick={() => { setFormat(item); setIssue(""); }}>
                                    <Icon size={16} aria-hidden="true" /> {item.toUpperCase()}
                                </button>)}
                        </div>
                        {format === "png" ? <>
                            <label>Resolução
                                <Select value={scale} onValueChange={choice => setScale(choice as PngScale)}
                                    options={[
                                        { value: "1", label: "Normal (1×)" },
                                        { value: "2", label: "Alta (2×)" },
                                        { value: "3", label: "Máxima (3×)" },
                                        ...(fitAvailable ? [{ value: "fit", label: "Ajustar aos limites" }] : []),
                                    ]} />
                            </label>
                            <label>Fundo
                                <Select value={background} onValueChange={choice => setBackground(choice)}
                                    options={[
                                        { value: "branco", label: "Branco" },
                                        { value: "transparente", label: "Transparente" },
                                        { value: "tema", label: "Tema atual" },
                                    ]} />
                            </label>
                        </> : <>
                            <label>Papel
                                <Select value={paper} onValueChange={choice => setPaper(choice)}
                                    options={[
                                        { value: "a4", label: "A4" },
                                        { value: "a3", label: "A3" },
                                        { value: "ajustado", label: "Ajustado ao conteúdo" },
                                    ]} />
                            </label>
                            {paper !== "ajustado" && <label>Orientação
                                <Select value={orientation} onValueChange={choice => setOrientation(choice)}
                                    options={[
                                        { value: "auto", label: "Automática" },
                                        { value: "retrato", label: "Retrato" },
                                        { value: "paisagem", label: "Paisagem" },
                                    ]} />
                            </label>}
                        </>}
                        <Button variant="primary" type="submit">
                            <Download size={15} aria-hidden="true" /> Exportar como {format.toUpperCase()}
                        </Button>
                    </fieldset>
                    {working && <p className={styles.status} role="status">Preparando o arquivo…</p>}
                    {issue && <p className={styles.status} role="alert">{issue}</p>}
                </form>
            </Popover.Content>
        </Popover.Portal>
    </Popover.Root>;
}
