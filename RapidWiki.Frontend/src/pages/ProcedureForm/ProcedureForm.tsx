import { ProcedureApproval } from "./ProcedureApproval";
import { ProcedureContent } from "@/pages/Procedure/ProcedureContent";
import { ContentVisibilityEditor, InitialVisibility } from "@/components/ContentVisibility/ContentVisibility";
import { useTheme } from "@/contexts/ThemeContext";
import { Button, ButtonLink, Field, Input, Textarea } from "@/design-system/Controls";
import { Select } from "@/design-system/Selectors";
import { MultiSelect } from "@/design-system/Selectors";
import { Callout } from "@/design-system/Feedback";
import { procedureListBack } from "@/routes/contentNavigation";
import { useToast } from "@/contexts/ToastContext";
import { getOperationError } from "@/api/operationError";
import {
    useCallback,
    useEffect,
    useRef,
    useState,
} from "react";

import {
    ArrowLeft,
    BookOpen,
    LoaderCircle,
} from "lucide-react";

import {
    Link,
    Navigate,
    useBlocker,
    useNavigate,
    useLocation,
    useParams,
    useSearchParams,
} from "react-router";

import { Dialog } from "@base-ui/react/dialog";

import { hasPendingImageUpload, parseTiptapJson, removeImageUploadNodes } from "@/lib/procedure-content";
import { SimpleEditor } from "@/components/tiptap-templates/simple/simple-editor";

import {
    createProcedure,
    getProcedureForEdit,
    updateProcedure,
} from "@/services/procedureService";

import { getDepartments } from "@/services/departmentService";

import { useAuth } from "@/hooks/useAuth";

import type { Department } from "@/types/Department";

import type {
    ProcedureInput,
    ProcedureStatus,
    ProcedureStatusLabel,
} from "@/types/Procedure";

import styles from "./ProcedureForm.module.css";


const EMPTY_FORM: ProcedureInput = {
    title: "",
    description: "",
    content: "",
    departmentIds: [],
    status: 0,
};


function statusLabelToValue(
    status: ProcedureStatusLabel
): ProcedureStatus {
    switch (status) {
        case "Publicado":
            return 1;

        case "Rascunho":
            return 0;
    }
}


export function ProcedureForm() {
    const { procedureId } = useParams();
    const [search] = useSearchParams();
    const department = procedureId ? null : search.get("department");
    return <ProcedureFormPage key={procedureId ?? `new-${department ?? ""}`} procedureId={procedureId} department={department} />;
}

function ProcedureFormPage({ procedureId, department }: { procedureId?: string; department: string | null }) {
    const navigate = useNavigate();
    const { state } = useLocation();
    const { theme } = useTheme();
    const [container, setContainer] = useState<HTMLDivElement | null>(null);
    const origin = procedureListBack(state);
    const fromDrafts = origin?.startsWith("/drafts") || origin?.startsWith("/procedures/drafts");
    const back = fromDrafts && origin ? origin : procedureId ? `/procedures/${procedureId}` : origin ?? "/";
    const backState = back === origin ? undefined : state;
    const notify = useToast();

    const { hasRole, can, user } = useAuth();

    const [nivelMinimo, setNivelMinimo] = useState(0);
    const [initialDepartments, setInitialDepartments] = useState<Department[]>([]);
    const [approvalOnly, setApprovalOnly] = useState(false);
    const [version, setVersion] = useState<number>();
    const [refresh, setRefresh] = useState(0);
    const reload = () => setRefresh(value => value + 1);
    const isAdmin = hasRole("Admin");
    const canReview = !!procedureId && can("procedimentos.consultar-edicao") && can("procedimentos.aprovar") &&
        user?.nivel === "gestor";
    const [savedForm, setSavedForm] = useState<ProcedureInput | null>(null);
    const [initialEditorContent, setInitialEditorContent] = useState<string | null>(null);
    const navigatingAfterSave = useRef(false);
    const continueEditingRef = useRef<HTMLButtonElement>(null);

    const documentationCalloutRef =
        useRef<HTMLDivElement | null>(null);

    const isEditing =
        Boolean(procedureId);

    const canManageProcedure =
        (hasRole("Admin") || hasRole("Editor")) &&
        (procedureId
            ? can("procedimentos.consultar-edicao") && can("procedimentos.atualizar")
            : can("procedimentos.criar"));


    const [
        departments,
        setDepartments,
    ] = useState<Department[]>([]);

    const [
        form,
        setForm,
    ] = useState<ProcedureInput>(
        EMPTY_FORM
    );

    const [
        loadedFor,
        setLoadedFor,
    ] = useState<string | null>(
        null
    );

    const [
        saving,
        setSaving,
    ] = useState(false);

    const [
        error,
        setError,
    ] = useState("");

    const [
        showFloatingDocumentation,
        setShowFloatingDocumentation,
    ] = useState(false);


    const loadKey =
        `${procedureId ?? "new"}-${refresh}`;

    const loading =
        loadedFor !== loadKey;


    const isDirty = !loading && savedForm !== null && (
        form.title !== savedForm.title ||
        form.description !== savedForm.description ||
        form.status !== savedForm.status ||
        form.departmentIds.length !== savedForm.departmentIds.length ||
        form.departmentIds.some((id) => !savedForm.departmentIds.includes(id)) ||
        (form.content !== savedForm.content && form.content !== initialEditorContent) ||
        (!procedureId && nivelMinimo !== 0)
    );

    const shouldBlock = useCallback(
        () => isDirty && !navigatingAfterSave.current,
        [isDirty]
    );
    const blocker = useBlocker(shouldBlock);

    useEffect(() => {
        if (!isDirty) return;

        function confirmUnload(event: BeforeUnloadEvent) {
            if (!navigatingAfterSave.current) {
                event.preventDefault();
                event.returnValue = true;
            }
        }

        window.addEventListener("beforeunload", confirmUnload);
        return () => window.removeEventListener("beforeunload", confirmUnload);
    }, [isDirty]);

    useEffect(() => {
        let ignore = false;

        async function loadData() {
            try {
                const departmentsData =
                    canManageProcedure ? await getDepartments() : [];

                if (ignore) {
                    return;
                }

                setDepartments(
                    departmentsData
                );

                let initialForm = department && departmentsData.some(item => item.id === department)
                    ? { ...EMPTY_FORM, departmentIds: [department] }
                    : EMPTY_FORM;
                if (procedureId) {
                    const procedure =
                        await getProcedureForEdit(
                            procedureId
                        );

                    if (ignore) {
                        return;
                    }

                    setVersion(procedure.version);
                    setApprovalOnly(procedure.approvalOnly === true);
                    setInitialDepartments(procedure.departments);
                    const content = parseTiptapJson(procedure.content);
                    initialForm = {
                        title:
                            procedure.title,

                        description:
                            procedure.description,

                        content: hasPendingImageUpload(content) && content
                            ? JSON.stringify(removeImageUploadNodes(content))
                            : procedure.content,

                        departmentIds:
                            procedure.departments.map(
                                (department) =>
                                    department.id
                            ),

                        status: isAdmin ? statusLabelToValue(procedure.status) : 0,
                    };
                }

                setForm(initialForm);
                setSavedForm(initialForm);
                setError("");
            } catch (error) {
                console.error(
                    "Erro ao carregar formulário:",
                    error
                );

                if (ignore) {
                    return;
                }

                setError(
                    "Não foi possível carregar os dados do formulário."
                );
            } finally {
                if (!ignore) {
                    setLoadedFor(
                        loadKey
                    );
                }
            }
        }

        loadData();

        return () => {
            ignore = true;
        };
    }, [
        procedureId,
        department,
        loadKey,
        canManageProcedure,
        isAdmin,
    ]);


    useEffect(() => {
        const element =
            documentationCalloutRef.current;

        if (!element) {
            return;
        }

        const observer =
            new IntersectionObserver(
                ([entry]) => {
                    setShowFloatingDocumentation(
                        !entry.isIntersecting
                    );
                },
                {
                    threshold: 0,
                }
            );

        observer.observe(
            element
        );

        return () => {
            observer.disconnect();
        };
    }, [loading]);


    function handleChange(
        field:
            | "title"
            | "description"
            | "content",
        value: string
    ) {
        setForm((current) => ({
            ...current,
            [field]: value,
        }));
    }


    function handleStatusChange(
        value: string
    ) {
        const status =
            Number(
                value
            ) as ProcedureStatus;

        setForm((current) => ({
            ...current,
            status,
        }));
    }


    async function handleSubmit(
        event:
            React.FormEvent<HTMLFormElement>
    ) {
        event.preventDefault();
        if (saving || !savedForm) return;

        if (hasPendingImageUpload(parseTiptapJson(form.content))) {
            setError("Conclua o envio das imagens ou remova os blocos de upload antes de salvar.");
            return;
        }

        if (
            form.departmentIds.length ===
            0
        ) {
            setError(
                "Selecione pelo menos um departamento."
            );

            return;
        }

        let action = "atualizar o procedimento";
        let success = "Procedimento atualizado com sucesso.";

        if (form.status === 0) {
            action = "salvar o rascunho";
            success = "Rascunho salvo com sucesso.";
        } else if (!procedureId) {
            action = "criar o procedimento";
            success = "Procedimento criado e publicado com sucesso.";
        } else if (savedForm.status === 0) {
            action = "publicar o procedimento";
            success = "Procedimento publicado com sucesso.";
        }

        setSaving(true);
        setError("");

        try {
            let procedure;

            if (procedureId) {
                procedure =
                    await updateProcedure(
                        procedureId,
                        form, version
                    );
            } else {
                procedure =
                    await createProcedure(
                        form, nivelMinimo
                    );
            }

            notify({ type: "success", message: success });
            setSavedForm(form);
            setInitialEditorContent(form.content);
            navigatingAfterSave.current = true;
            try {
                if (form.status === 0 && procedureId)
                    reload();
                else
                    navigate(form.status === 0 ? `/procedures/${procedure.id}/edit` : `/procedures/${procedure.id}`, { state });
            } finally {
                navigatingAfterSave.current = false;
            }
        } catch (error) {
            const message = getOperationError(error, `Não foi possível ${action}.`);
            if (message) {
                setError(message);
                notify({ type: "error", message });
            }
        } finally {
            setSaving(false);
        }
    }


    if (!canManageProcedure && !canReview) {
        return (
            <Navigate
                to={
                    procedureId
                        ? `/procedures/${procedureId}`
                        : "/"
                }
                replace
            />
        );
    }


    if (loading) {
        return (
            <div
                className={
                    styles.loading
                }
            >
                <LoaderCircle
                    size={24}
                    className={
                        styles.loadingIcon
                    }
                />
            </div>
        );
    }


    if (!savedForm && error) {
        return <div className={styles.page} data-rw-theme={theme}>
            <Callout tone="danger" role="alert" title={error}><Button onClick={reload}>Tentar novamente</Button></Callout>
        </div>;
    }

    const approval = procedureId && version !== undefined && (
        <ProcedureApproval key={loadKey} id={procedureId} version={version}
            disabled={isDirty || saving} onVersion={setVersion} reload={reload} />
    );

    if (!canManageProcedure || approvalOnly) {
        return <div className={styles.page} data-rw-theme={theme}>
            <ButtonLink variant="ghost" to={fromDrafts ? back : "/procedures/drafts"}>Voltar aos rascunhos</ButtonLink>
            <h1>{form.title}</h1>
            <p>{form.description}</p>
            {approval}
            <ProcedureContent content={form.content} />
        </div>;
    }

    const editableDepartmentIds = new Set(departments.map(item => item.id));
    const departmentOptions = [
        ...departments.map(item => ({ value: item.id, label: item.name })),
        ...initialDepartments.filter(item => !editableDepartmentIds.has(item.id))
            .map(item => ({ value: item.id, label: item.name, disabled: true })),
    ];

    return (
        <div className={styles.page} data-rw-theme={theme} ref={setContainer}>
            <Dialog.Root
                open={blocker.state === "blocked"}
                onOpenChange={(open) => {
                    if (!open && blocker.state === "blocked") blocker.reset();
                }}
            >
                <Dialog.Portal container={container}>
                    <Dialog.Backdrop className={styles.discardBackdrop} />
                    <Dialog.Popup className={styles.discardDialog} initialFocus={continueEditingRef}>
                        <Dialog.Title>Descartar alterações?</Dialog.Title>
                        <Dialog.Description>
                            Você possui alterações não salvas neste procedimento. Se sair agora, todas as alterações realizadas desde o último salvamento serão perdidas.
                        </Dialog.Description>
                        <div className={styles.discardActions}>
                            <Dialog.Close render={<Button ref={continueEditingRef} />}>
                                Continuar editando
                            </Dialog.Close>
                            <Button variant="danger" disabled={saving} onClick={() => blocker.proceed?.()}>
                                Descartar alterações
                            </Button>
                        </div>
                    </Dialog.Popup>
                </Dialog.Portal>
            </Dialog.Root>
            <ButtonLink to={back} state={backState} variant="ghost">
                <ArrowLeft size={16} aria-hidden="true" /> {fromDrafts ? "Voltar aos rascunhos" : procedureId ? "Voltar ao procedimento" : "Voltar"}
            </ButtonLink>


            <header
                className={
                    styles.header
                }
            >
                <h1>
                    {isEditing
                        ? "Editar procedimento"
                        : "Novo procedimento"}
                </h1>

                <p>
                    {isEditing
                        ? "Atualize as informações e o conteúdo do procedimento."
                        : "Crie um novo procedimento para a base de conhecimento."}
                </p>
            </header>


            <aside className={styles.documentationCallout} ref={documentationCalloutRef}>
                <BookOpen size={20} aria-hidden="true" />
                <div>
                    <strong>Padrão de documentação</strong>
                    <p>Veja como estruturar o título, o resumo e as instruções do procedimento.</p>
                </div>
                <Link to="/documentation-standard" target="_blank" rel="noopener noreferrer"
                    className={styles.documentationLink}>Consultar padrão</Link>
            </aside>

            {approval}

            <form
                className={
                    styles.form
                }
                onSubmit={
                    handleSubmit
                }
            >
                <div className={styles.formFields} inert={saving} aria-busy={saving}>
                    <fieldset className={styles.formSection}>
                        <legend>Identificação</legend>
                        <Field id="title" label="Título" required>
                            {props => <Input {...props} value={form.title} onChange={event => handleChange("title", event.target.value)} />}
                        </Field>
                        <Field id="description" label="Descrição" required>
                            {props => <Textarea {...props} value={form.description} onChange={event => handleChange("description", event.target.value)} />}
                        </Field>
                    </fieldset>

                    <fieldset className={styles.formSection}>
                        <legend>Acesso e publicação</legend>
                        <Field id="procedure-departments" label="Departamentos">
                            {props => <MultiSelect {...props} value={form.departmentIds} options={departmentOptions}
                                placeholder="Selecione um ou mais departamentos" onValueChange={departmentIds => {
                                    setForm(current => ({ ...current, departmentIds }));
                                    setError("");
                                }} />}
                        </Field>
                        <div className={styles.settings}>
                            {procedureId
                                ? <ContentVisibilityEditor kind="procedimentos" id={procedureId} />
                                : <InitialVisibility value={nivelMinimo} onChange={setNivelMinimo} disabled={saving} />}
                            {isAdmin && <Field id="status" label="Status">
                                {props => <Select {...props} value={form.status} onValueChange={handleStatusChange}
                                    options={[{ value: 0, label: "Rascunho" }, { value: 1, label: "Publicado" }]} />}
                            </Field>}
                        </div>
                    </fieldset>

                    <fieldset className={styles.formSection}>
                        <legend>Conteúdo</legend>
                        <div className={styles.editorWrapper}>
                            <SimpleEditor
                                onReady={content => setInitialEditorContent(initial => initial ?? content)}
                                value={form.content}
                                onChange={content => handleChange("content", content)}
                            />
                        </div>
                    </fieldset>
                </div>
                {error && <Callout tone="danger" role="alert" title={error} />}
                <div className={styles.actions}>
                    <span className={styles.saveStatus} role="status">
                        {saving ? "Salvando…" : isDirty ? "Alterações não salvas" : isEditing ? "Alterações salvas" : ""}
                    </span>
                    <ButtonLink to={back} state={backState} inert={saving}>Cancelar</ButtonLink>
                    <Button type="submit" variant="primary" loading={saving} disabled={!savedForm}>
                        {form.status === 0 ? "Salvar rascunho" : isEditing ? "Publicar alterações" : "Publicar procedimento"}
                    </Button>
                </div>
            </form>


            {showFloatingDocumentation && (
                <Link
                    to="/documentation-standard"
                    target="_blank"
                    rel="noopener noreferrer"
                    className={
                        styles.floatingDocumentation
                    }
                    title="Consultar padrão de documentação"
                >
                    <BookOpen
                        size={18}
                    />

                    <span>
                        Consultar padrão
                    </span>
                </Link>
            )}
        </div>
    );
}