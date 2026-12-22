import { ArrowUp, FilePlus, List, Moon, Sun, TriangleAlert } from "lucide-react";
import { useEffect, useState, type ReactNode } from "react";
import { useTheme } from "@/contexts/ThemeContext";
import { Button } from "@/design-system/Controls";
import { Callout } from "@/design-system/Feedback";
import { ActionMenu, ConfirmDialog } from "@/design-system/Overlays";
import { FormExample, TableExample } from "./Examples";
import styles from "./DesignSystemDemo.module.scss";

const sections = [
    { id: "fundamentos", title: "Fundamentos" },
    { id: "acoes", title: "Ações" },
    { id: "formularios", title: "Formulários" },
    { id: "tabelas", title: "Tabelas" },
    { id: "feedback", title: "Feedback" },
] as const;

const palette = [
    { name: "Primária", token: "primary" },
    { name: "Sucesso", token: "success" },
    { name: "Erro", token: "danger" },
    { name: "Alerta", token: "warning" },
    { name: "Borda", token: "border" },
    { name: "Texto", token: "text" },
] as const;

function Section({ section, description, children }: {
    section: (typeof sections)[number];
    description: string;
    children: ReactNode;
}) {
    return (
        <section id={section.id} className={styles.section} aria-labelledby={section.id + "-titulo"}>
            <div className={styles.sectionHeader}>
                <h2 id={section.id + "-titulo"} tabIndex={-1}>{section.title}</h2>
                <p>{description}</p>
            </div>
            {children}
        </section>
    );
}

function focusElement(id: string) {
    document.getElementById(id)?.focus();
}

function goToSection(id: string) {
    window.location.hash = id;
    return document.getElementById(id + "-titulo");
}

function Actions({ container }: { container: HTMLElement | null }) {
    const [loading, setLoading] = useState(false);
    const [finished, setFinished] = useState(false);

    useEffect(() => {
        if (!loading) return;
        const timer = window.setTimeout(() => {
            setLoading(false);
            setFinished(true);
        }, 850);
        return () => window.clearTimeout(timer);
    }, [loading]);

    return (
        <div className={styles.panel}>
            <div className={styles.actionGroups}>
                <div className={styles.group}>
                    <h3>Variantes</h3>
                    <div className={styles.row}>
                        <Button variant="primary" onClick={() => focusElement("exemplo-titulo")}>
                            <FilePlus size={16} aria-hidden="true" /> Novo exemplo
                        </Button>
                        <Button onClick={() => focusElement("busca-exemplos")}>
                            <List size={16} aria-hidden="true" /> Ver tabela
                        </Button>
                        <ActionMenu
                            label="Mais opções"
                            variant="ghost"
                            container={container}
                            items={[
                                { label: "Ver fundamentos", onSelect: () => goToSection("fundamentos") },
                                { label: "Ver feedback", onSelect: () => goToSection("feedback") },
                                { label: "Exportar dados", disabled: true },
                            ]}
                        />
                    </div>
                </div>
                <div className={styles.group}>
                    <h3>Estados</h3>
                    <div className={styles.row}>
                        <Button
                            loading={loading}
                            onClick={() => { setFinished(false); setLoading(true); }}
                        >
                            {loading ? "Processando…" : "Simular carregamento"}
                        </Button>
                        <Button disabled>Desabilitado</Button>
                    </div>
                    <p className={styles.actionNote} role="status">
                        {finished ? "Simulação concluída." : "Use Tab para conferir o foco."}
                    </p>
                </div>
            </div>
        </div>
    );
}

export function DesignSystemDemo() {
    const { theme, toggleTheme } = useTheme();
    const [container, setContainer] = useState<HTMLDivElement | null>(null);
    const [section, setSection] = useState(() => window.location.hash.slice(1) || "fundamentos");
    const [cleared, setCleared] = useState(false);

    useEffect(() => {
        function syncSection() {
            setSection(window.location.hash.slice(1) || "fundamentos");
        }
        window.addEventListener("hashchange", syncSection);
        return () => window.removeEventListener("hashchange", syncSection);
    }, []);

    return (
        <div ref={setContainer} data-rw-theme={theme} data-rw-canvas className={styles.shell}>
            <a className={styles.skipLink} href="#conteudo">Ir para o conteúdo</a>
            <header className={styles.topbar}>
                <div className={styles.topbarInner}>
                    <div className={styles.brand}>
                        <img src="/favicon.png" width={26} height={26} alt="" />
                        <span>RapidWiki</span>
                    </div>
                    <div className={styles.theme} role="group" aria-label="Tema de visualização">
                        <Button iconOnly variant="ghost" aria-label="Tema claro" aria-pressed={theme === "light"}
                            onClick={() => { if (theme === "dark") toggleTheme(); }}>
                            <Sun size={17} aria-hidden="true" />
                        </Button>
                        <Button iconOnly variant="ghost" aria-label="Tema escuro" aria-pressed={theme === "dark"}
                            onClick={() => { if (theme === "light") toggleTheme(); }}>
                            <Moon size={17} aria-hidden="true" />
                        </Button>
                    </div>
                </div>
            </header>
            <div className={styles.layout}>
                <nav className={styles.navigation} aria-label="Nesta página">
                    {sections.map(({ id, title }) => (
                        <a key={id} href={"#" + id} aria-current={section === id ? "location" : undefined}
                            onClick={() => requestAnimationFrame(() => focusElement(id + "-titulo"))}>{title}</a>
                    ))}
                </nav>
                <main className={styles.content} id="conteudo" tabIndex={-1}>
                    <div className={styles.intro}>
                        <h1>Design System</h1>
                        <p>Componentes e padrões de interface da RapidWiki.</p>
                    </div>
                    <Section section={sections[0]} description="Paleta semântica e tipografia nos dois temas.">
                        <div className={styles.foundation}>
                            <div className={styles.panel}>
                                <h3>Cores</h3>
                                <ul className={styles.palette}>
                                    {palette.map(({ name, token }) => (
                                        <li key={token}>
                                            <span className={styles.swatch} data-color={token} aria-hidden="true" />
                                            <span>{name}</span>
                                            <code>{"--rw-" + token}</code>
                                        </li>
                                    ))}
                                </ul>
                            </div>
                            <div className={styles.panel}>
                                <h3>Tipografia</h3>
                                <strong className={styles.typeSample}>Base de conhecimento</strong>
                                <p className={styles.typeDetail}>Space Grotesk para títulos</p>
                                <p className={styles.typeDetail}>Inter para textos e controles</p>
                            </div>
                        </div>
                    </Section>
                    <Section section={sections[1]} description="Hierarquia, foco e feedback durante uma ação.">
                        <Actions container={container} />
                    </Section>
                    <Section section={sections[2]} description="Validação contextual e salvamento com dados de exemplo.">
                        <FormExample />
                    </Section>
                    <Section section={sections[3]} description="Pesquisa, ordenação e paginação de documentos fictícios.">
                        <TableExample />
                    </Section>
                    <Section section={sections[4]} description="Mensagens de estado e confirmação de ações.">
                        <div className={styles.feedbackGrid}>
                            <div className={styles.panel}>
                                <h3>Mensagens em contexto</h3>
                                <div className={styles.messageList}>
                                    <Callout tone="success" title="Alterações salvas." />
                                    <Callout tone="info" title="Nova revisão disponível." />
                                    <Callout tone="warning" title="A aprovação do setor está pendente." />
                                    <Callout tone="danger" title="Não foi possível salvar.">Revise os campos destacados e tente novamente.</Callout>
                                </div>
                            </div>
                            <div className={styles.panel}>
                                <h3>Confirmação</h3>
                                <p className={styles.typeDetail}>O foco inicial vai para Cancelar. Esc fecha a janela e devolve o foco à ação de origem.</p>
                                <div className={styles.row}>
                                    <ConfirmDialog
                                        container={container}
                                        trigger={<Button variant="danger"><TriangleAlert size={16} aria-hidden="true" /> Limpar exemplo</Button>}
                                        title="Limpar o exemplo?"
                                        description="Isso altera apenas a mensagem desta demonstração."
                                        confirmLabel="Limpar exemplo"
                                        variant="danger"
                                        onConfirm={() => setCleared(true)}
                                    />
                                    {cleared && <Button onClick={() => setCleared(false)}>Restaurar mensagem</Button>}
                                </div>
                                <p className={styles.actionNote} role="status">
                                    {cleared ? "Exemplo limpo." : "O exemplo está disponível."}
                                </p>
                            </div>
                        </div>
                    </Section>
                    <a className={styles.back} href="#conteudo">
                        <ArrowUp size={16} aria-hidden="true" /> Voltar ao início
                    </a>
                </main>
            </div>
        </div>
    );
}
