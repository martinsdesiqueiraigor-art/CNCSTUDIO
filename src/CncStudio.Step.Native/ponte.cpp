// STEP-PONTE-01: ponte entre o C# e o OpenCASCADE. Lê um STEP e devolve cada face com o tipo e as medidas exatas do CAD, e os
// triângulos de cada face. ABI C: nenhuma exceção nem tipo do C++ passa daqui. Usa as bibliotecas do OpenCASCADE que já vêm no
// pacote OcctNet.Wrapper, sem alterar nenhuma.
#include <BRepAdaptor_Surface.hxx>
#include <BRepGProp.hxx>
#include <BRepMesh_IncrementalMesh.hxx>
#include <BRep_Tool.hxx>
#include <GProp_GProps.hxx>
#include <Interface_InterfaceModel.hxx>
#include <Poly_Triangulation.hxx>
#include <STEPControl_Reader.hxx>
#include <StepShape_ConnectedFaceSet.hxx>
#include <StepShape_Face.hxx>
#include <TopExp.hxx>
#include <TopLoc_Location.hxx>
#include <TopTools_IndexedMapOfShape.hxx>
#include <TopoDS.hxx>
#include <TopoDS_Face.hxx>
#include <TransferBRep.hxx>
#include <Transfer_Binder.hxx>
#include <Transfer_TransientProcess.hxx>
#include <XSControl_TransferReader.hxx>
#include <XSControl_WorkSession.hxx>
#include <gp_Cone.hxx>
#include <gp_Cylinder.hxx>
#include <gp_Pln.hxx>
#include <gp_Sphere.hxx>
#include <gp_Torus.hxx>

#include <cstdint>
#include <memory>
#include <sstream>
#include <string>

#ifdef _WIN32
#define PONTE extern "C" __declspec(dllexport)
#else
#define PONTE extern "C" __attribute__((visibility("default")))
#endif

namespace
{
struct Leitura
{
    TopoDS_Shape forma;
    TopTools_IndexedMapOfShape faces;
    int32_t perdidas = 0;
};

// Faces que estão no arquivo, em corpo que foi lido, e que o OpenCASCADE não conseguiu montar (somem caladas da peça)
int32_t ContarPerdidas(const STEPControl_Reader& leitor)
{
    const Handle(XSControl_WorkSession) sessao = leitor.WS();
    const Handle(Interface_InterfaceModel) modelo = sessao->Model();
    const Handle(Transfer_TransientProcess) processo = sessao->TransferReader()->TransientProcess();
    int32_t perdidas = 0;
    for (int i = 1; i <= modelo->NbEntities(); i++)
    {
        const Handle(StepShape_ConnectedFaceSet) casca = Handle(StepShape_ConnectedFaceSet)::DownCast(modelo->Value(i));
        if (casca.IsNull() || processo->MapIndex(casca) == 0)
        {
            continue; // casca que não faz parte do que foi lido
        }

        for (int k = 1; k <= casca->NbCfsFaces(); k++)
        {
            const Handle(Transfer_Binder) resultado = processo->Find(casca->CfsFacesValue(k));
            if (resultado.IsNull() || TransferBRep::ShapeResult(resultado).IsNull())
            {
                perdidas++;
            }
        }
    }

    return perdidas;
}
} // namespace

// Espelho de StepFaceReader.NativeFace (C#): mesma ordem e mesmos tamanhos
struct PonteFace
{
    int32_t tipo;       // GeomAbs_SurfaceType: 0 plano, 1 cilindro, 2 cone, 3 esfera, 4 toro; o resto é superfície livre
    int32_t invertida;  // 1 = a normal da face é contrária à da superfície (parede de furo, filete interno)
    int32_t triangulos;
    int32_t reserva;
    double origem[3];
    double eixo[3];
    double raio;        // cilindro, cone (no plano de referência), esfera, toro (raio maior)
    double raioMenor;   // toro
    double meioAngulo;  // cone, em rad
    double area;
};

enum { PonteOk = 0, PonteNaoLeu = 1, PonteVazio = 2, PonteFalhou = 3 };

PONTE int32_t casillas_step_ler(const uint8_t* dados, int32_t tamanho, double linear, double angular, void** saida)
{
    if (saida == nullptr || dados == nullptr || tamanho <= 0)
    {
        return PonteNaoLeu;
    }

    *saida = nullptr;
    try
    {
        std::istringstream fluxo(std::string(reinterpret_cast<const char*>(dados), static_cast<size_t>(tamanho)));
        STEPControl_Reader leitor;
        if (leitor.ReadStream("peca.step", fluxo) != IFSelect_RetDone)
        {
            return PonteNaoLeu;
        }

        leitor.TransferRoots();
        auto leitura = std::make_unique<Leitura>();
        leitura->forma = leitor.OneShape();
        if (leitura->forma.IsNull())
        {
            return PonteVazio;
        }

        TopExp::MapShapes(leitura->forma, TopAbs_FACE, leitura->faces);
        if (leitura->faces.IsEmpty())
        {
            return PonteVazio;
        }

        leitura->perdidas = ContarPerdidas(leitor);
        BRepMesh_IncrementalMesh malha(leitura->forma, linear, Standard_False, angular, Standard_True);
        *saida = leitura.release();
        return PonteOk;
    }
    catch (...)
    {
        return PonteFalhou;
    }
}

PONTE int32_t casillas_step_faces(const void* leitura)
{
    return static_cast<const Leitura*>(leitura)->faces.Extent();
}

PONTE int32_t casillas_step_perdidas(const void* leitura)
{
    return static_cast<const Leitura*>(leitura)->perdidas;
}

PONTE int32_t casillas_step_face(const void* leitura, int32_t indice, PonteFace* saida)
{
    try
    {
        const TopoDS_Face face = TopoDS::Face(static_cast<const Leitura*>(leitura)->faces(indice + 1));
        const BRepAdaptor_Surface superficie(face);
        PonteFace f{};
        f.tipo = static_cast<int32_t>(superficie.GetType());
        f.invertida = face.Orientation() == TopAbs_REVERSED ? 1 : 0;
        gp_Ax1 eixo;
        switch (superficie.GetType())
        {
            case GeomAbs_Plane:
                eixo = superficie.Plane().Axis();
                break;
            case GeomAbs_Cylinder:
                eixo = superficie.Cylinder().Axis();
                f.raio = superficie.Cylinder().Radius();
                break;
            case GeomAbs_Cone:
                eixo = superficie.Cone().Axis();
                f.raio = superficie.Cone().RefRadius();
                f.meioAngulo = superficie.Cone().SemiAngle();
                break;
            case GeomAbs_Sphere:
                eixo = superficie.Sphere().Position().Axis();
                f.raio = superficie.Sphere().Radius();
                break;
            case GeomAbs_Torus:
                eixo = superficie.Torus().Axis();
                f.raio = superficie.Torus().MajorRadius();
                f.raioMenor = superficie.Torus().MinorRadius();
                break;
            default:
                break;
        }

        const gp_Pnt o = eixo.Location();
        const gp_Dir d = eixo.Direction();
        f.origem[0] = o.X();
        f.origem[1] = o.Y();
        f.origem[2] = o.Z();
        f.eixo[0] = d.X();
        f.eixo[1] = d.Y();
        f.eixo[2] = d.Z();

        GProp_GProps medidas;
        BRepGProp::SurfaceProperties(face, medidas);
        f.area = medidas.Mass();

        TopLoc_Location posicao;
        const Handle(Poly_Triangulation) malha = BRep_Tool::Triangulation(face, posicao);
        f.triangulos = malha.IsNull() ? 0 : malha->NbTriangles();
        *saida = f;
        return PonteOk;
    }
    catch (...)
    {
        return PonteFalhou;
    }
}

// Copia os triângulos da face: 9 números por triângulo, com a normal para fora da face. "capacidade" em triângulos.
PONTE int32_t casillas_step_triangulos(const void* leitura, int32_t indice, double* saida, int32_t capacidade)
{
    try
    {
        const TopoDS_Face face = TopoDS::Face(static_cast<const Leitura*>(leitura)->faces(indice + 1));
        TopLoc_Location posicao;
        const Handle(Poly_Triangulation) malha = BRep_Tool::Triangulation(face, posicao);
        const int total = malha.IsNull() ? 0 : malha->NbTriangles();
        if (total > capacidade)
        {
            return PonteFalhou;
        }

        const gp_Trsf t = posicao.Transformation();
        const bool vira = face.Orientation() == TopAbs_REVERSED;
        for (int i = 1; i <= total; i++)
        {
            int v[3];
            malha->Triangle(i).Get(v[0], v[1], v[2]);
            if (vira)
            {
                std::swap(v[1], v[2]);
            }

            for (int n : v)
            {
                const gp_Pnt p = malha->Node(n).Transformed(t);
                *saida++ = p.X();
                *saida++ = p.Y();
                *saida++ = p.Z();
            }
        }

        return PonteOk;
    }
    catch (...)
    {
        return PonteFalhou;
    }
}

PONTE void casillas_step_fechar(void* leitura)
{
    delete static_cast<Leitura*>(leitura);
}
