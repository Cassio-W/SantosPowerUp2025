using Mandato.Content;
using Mandato.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Mandato.Editor.Tests
{
    [TestFixture]
    public class MandatoValidatorTests
    {
        [Test]
        public void ValidateAllContent_RunsAndReturnsZeroErrorsForCleanProject()
        {
            int errors = MandatoValidator.ValidateAllContent();
            Assert.AreEqual(0, errors, $"ValidateAllContent encontrou {errors} erro(s) de catálogo.");
        }

        [Test]
        public void ValidatePipelineCI_ReturnsTrueForCleanProject()
        {
            bool passed = MandatoValidator.ValidatePipelineCI();
            Assert.IsTrue(passed, "ValidatePipelineCI falhou no projeto limpo.");
        }

        [Test]
        public void ValidateElectionCampaign_PassesForValidDefault_AndFailsForInvalidConfig()
        {
            var validDef = ScriptableObject.CreateInstance<ElectionCampaignDefinition>();
            validDef.balance = ElectionBalance.CreateDefault();
            try
            {
                int validErrors = MandatoValidator.ValidateElectionCampaign(validDef, checkBuildSettings: false);
                Assert.AreEqual(0, validErrors, "Configuração padrão da campanha eleitoral deveria ser válida.");

                // Invalida debateMonthIndex (< startMonthIndex) e limpa lista de rivais
                validDef.balance.debateMonthIndex = 10;
                validDef.balance.rivals.Clear();
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("debateMonthIndex"));
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("rivals"));
                int invalidErrors = MandatoValidator.ValidateElectionCampaign(validDef, checkBuildSettings: false);
                Assert.GreaterOrEqual(invalidErrors, 2, "Configuração inválida deveria reportar ao menos 2 erros.");
            }
            finally
            {
                Object.DestroyImmediate(validDef);
            }
        }
    }
}
